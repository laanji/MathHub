using System.Text.Json;
using MathHub.Infrastructure.Integration;
using MathHub.Infrastructure.Persistence;
using MathHub.Infrastructure.Security;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;
namespace MathHub.Infrastructure.Groups;
public sealed record TransferCommand(Guid EnrollmentId,Guid TargetGroupId);
public sealed record AutoTransferCommand(Guid StudentId,string Slot);
public sealed record ReserveSlotCommand(Guid CourseId,Guid CohortDefinitionId,string Slot,Guid? TeacherId);
public sealed class GroupTransferService(MathHubDbContext db,IntegrationService rules,CohortSettingsService cohorts)
{
    public async Task Move(Guid actor,TransferCommand command,bool administrator,CancellationToken ct)
    {
        var snapshot=await db.Enrollments.AsNoTracking().SingleOrDefaultAsync(e=>e.Id==command.EnrollmentId,ct)??throw Error("Запис не знайдено.",ErrorKind.NotFound);
        if(!administrator)
        {
            await rules.Student(actor,snapshot.StudentId,false,ct);
            if(!await (from t in db.Tests join m in db.LearningModules on t.ModuleId equals m.Id join g in db.Groups on m.GroupId equals g.Id where t.StudentId==snapshot.StudentId && t.Kind=="Exit" && t.Status=="Completed" && g.CourseId==snapshot.CourseId select t.Id).AnyAsync(ct))throw Error("Перехід нового рівня доступний після підсумкового тесту.");
        }
        await using var tx=db.Database.CurrentTransaction==null?await db.Database.BeginTransactionAsync(ct):null;var user=await rules.LockUser(snapshot.StudentId,ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610051)",ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.courses WHERE id={snapshot.CourseId} FOR UPDATE",ct);
        var current=await db.Enrollments.SingleAsync(e=>e.Id==snapshot.Id,ct);
        if(current.Status!="Active")throw Error("Переносити можна лише чинний запис.");
        if(current.GroupId==command.TargetGroupId)return;
        foreach(var groupId in new[]{current.GroupId,command.TargetGroupId}.Order())await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.cohort_groups WHERE id={groupId} FOR UPDATE",ct);
        var target=await db.Groups.SingleOrDefaultAsync(g=>g.Id==command.TargetGroupId && g.CourseId==snapshot.CourseId && !g.Archived,ct)??throw Error("Оберіть чинну групу цього самого курсу.");
        var definition=await cohorts.ResolveAsync(IdentityService.Age(user.BirthDate,rules.Now),ct);
        if(target.CohortDefinitionId!=definition.Id)throw Error("Група не відповідає поточній віковій когорті.");
        var course=await db.Courses.SingleAsync(c=>c.Id==snapshot.CourseId,ct);
        var scores=await db.Enrollments.Where(e=>e.GroupId==target.Id && (e.Status=="Active" || e.Status=="Reserved" && e.ReservedUntil>rules.Now)).Select(e=>e.ScoreAtEntry).ToListAsync(ct);
        if(scores.Count>=(course.Format=="Individual"?1:5))throw Error("Група вже заповнена.",ErrorKind.Conflict);
        var score=user.MathScore??throw Error("Потрібен рейтинг знань.");scores.Add(score);
        if(scores.Max()-scores.Min()>target.DeltaLimit || target.DeltaLimit==10 && (!user.ExtendedGroupConsent || user.WaitingSince>rules.Now.AddDays(-7)))throw Error("Перехід порушує правило різниці балів або розширеної згоди.");
        var otherGroups=await db.Enrollments.Where(e=>e.StudentId==user.Id && e.Status=="Active" && e.Id!=current.Id).Select(e=>e.GroupId).ToListAsync(ct);
        if(await (from a in db.Lessons from b in db.Lessons where a.GroupId==target.Id && a.Status=="Scheduled" && a.StartsAt>rules.Now && otherGroups.Contains(b.GroupId) && b.Status=="Scheduled" && a.StartsAt<b.StartsAt.AddMinutes(b.DurationMinutes) && b.StartsAt<a.StartsAt.AddMinutes(a.DurationMinutes) select a.Id).AnyAsync(ct))throw Error("Заняття нової групи перетинаються з іншим вашим курсом.",ErrorKind.Conflict);
        current.Status="Left";current.LeftAt=rules.Now;await db.SaveChangesAsync(ct);
        var next=new EnrollmentRow{StudentId=user.Id,CourseId=current.CourseId,GroupId=target.Id,Status="Active",ScoreAtEntry=score,PriceSnapshot=current.PriceSnapshot,CreatedAt=rules.Now,ReservedUntil=rules.Now};db.Enrollments.Add(next);
        foreach(var module in await db.LearningModules.Where(m=>m.GroupId==target.Id && m.Status=="Open").ToListAsync(ct))if(!await db.ModuleParticipants.AnyAsync(p=>p.ModuleId==module.Id && p.StudentId==user.Id,ct))db.ModuleParticipants.Add(new(){ModuleId=module.Id,StudentId=user.Id,InitialScore=score});
        await rules.Notify(user.Id,$"transfer:{next.Id}","Навчальну групу змінено","Новий розклад: "+target.Slot+". Історія та зафіксована ціна збережені.",ct);rules.Audit(actor,"group.transfer",next.Id);await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);
    }
    public async Task AutoMove(Guid actor,Guid moduleId,AutoTransferCommand command,CancellationToken ct)
    {
        var slot=Text(command.Slot,150,"Часовий слот");
        await rules.Student(actor,command.StudentId,false,ct);
        var module=await db.LearningModules.AsNoTracking().SingleOrDefaultAsync(m=>m.Id==moduleId,ct)??throw Error("Модуль не знайдено.");
        var sourceGroup=await db.Groups.AsNoTracking().SingleAsync(g=>g.Id==module.GroupId,ct);
        if(!await db.Tests.AnyAsync(t=>t.ModuleId==moduleId && t.StudentId==command.StudentId && t.Kind=="Exit" && t.Status=="Completed",ct))throw Error("Спочатку завершіть підсумковий тест цього модуля.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var user=await rules.LockUser(command.StudentId,ct);
        var payload=IdentityService.Hash(slot);
        var receipt=await db.Receipts.SingleOrDefaultAsync(r=>r.StudentId==user.Id && r.Scope=="module.regroup" && r.RequestId==moduleId,ct);
        if(receipt!=null){if(receipt.PayloadHash!=payload)throw Error("Для цього модуля групу вже обрано. Інший перехід погодьте з адміністратором.",ErrorKind.Conflict);return;}
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610051)",ct);
        var current=await db.Enrollments.SingleOrDefaultAsync(e=>e.StudentId==user.Id && e.CourseId==sourceGroup.CourseId && e.Status=="Active",ct)??throw Error("Потрібен чинний запис на цей курс.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.courses WHERE id={sourceGroup.CourseId} FOR UPDATE",ct);
        var course=await db.Courses.SingleAsync(c=>c.Id==sourceGroup.CourseId,ct);
        if(!course.Active || !JsonSerializer.Deserialize<string[]>(course.SlotsJson)!.Contains(slot))throw Error("Оберіть доступний розклад курсу.");
        var definition=await cohorts.ResolveAsync(IdentityService.Age(user.BirthDate,rules.Now),ct);
        var score=user.MathScore??throw Error("Потрібен рейтинг знань.");
        var candidates=await db.Groups.Where(g=>g.CourseId==course.Id && g.Id!=current.GroupId && g.CohortDefinitionId==definition.Id && g.Slot==slot && !g.Archived && g.DeltaLimit==5).OrderBy(g=>g.CreatedAt).ToListAsync(ct);
        GroupRow? selected=null;
        foreach(var candidate in candidates)
        {
            var scores=await db.Enrollments.Where(e=>e.GroupId==candidate.Id && (e.Status=="Active" || e.Status=="Reserved" && e.ReservedUntil>rules.Now)).Select(e=>e.ScoreAtEntry).ToListAsync(ct);
            if(scores.Count>=(course.Format=="Individual"?1:5))continue;scores.Add(score);
            if(scores.Max()-scores.Min()<=5){selected=candidate;break;}
        }
        if(selected==null){selected=new GroupRow{CourseId=course.Id,CohortDefinitionId=definition.Id,AgeCohort=definition.Name,Slot=slot,TeacherId=course.TeacherId,CreatedAt=rules.Now};db.Groups.Add(selected);await db.SaveChangesAsync(ct);}
        await Move(actor,new(current.Id,selected.Id),false,ct);
        db.Receipts.Add(new(){StudentId=user.Id,Scope="module.regroup",RequestId=moduleId,PayloadHash=payload,ResponseJson="{}"});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task CreateSlot(Guid actor,ReserveSlotCommand command,CancellationToken ct)
    {
        var slot=Text(command.Slot,150,"Резервний слот");await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610051)",ct);
        var course=await db.Courses.FromSqlInterpolated($"SELECT * FROM groups.courses WHERE id={command.CourseId} FOR UPDATE").SingleOrDefaultAsync(ct)??throw Error("Курс не знайдено.");
        if(!course.Active)throw Error("Курс архівовано.");
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(610061)",ct);
        var revision=await db.CohortPolicies.Select(p=>p.Version).SingleAsync(ct);var definition=await db.AgeCohorts.SingleOrDefaultAsync(c=>c.Id==command.CohortDefinitionId && c.Revision==revision,ct)??throw Error("Оберіть поточну вікову когорту.");
        if(command.TeacherId.HasValue && !await db.Teachers.AnyAsync(t=>t.Id==command.TeacherId && t.Active && t.Verified && t.UserId!=null,ct))throw Error("Оберіть підтвердженого викладача.");
        var slots=JsonSerializer.Deserialize<string[]>(course.SlotsJson)!;
        if(!slots.Contains(slot)){if(slots.Length>=10)throw Error("У курсу вже 10 слотів.");course.SlotsJson=JsonSerializer.Serialize(slots.Append(slot));}
        var group=new GroupRow{CourseId=course.Id,CohortDefinitionId=definition.Id,AgeCohort=definition.Name,Slot=slot,TeacherId=command.TeacherId??course.TeacherId,CreatedAt=rules.Now};db.Groups.Add(group);rules.Audit(actor,"group.reserve-slot",group.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
