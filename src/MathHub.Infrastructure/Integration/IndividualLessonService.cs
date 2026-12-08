using System.Text.Json;
using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Learning.Domain;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;
namespace MathHub.Infrastructure.Integration;

public sealed record IndividualChangeCommand(Guid StudentId,Guid RequestId,DateTimeOffset? NewStartsAt=null);
public sealed class IndividualLessonService(MathHubDbContext db,IntegrationService rules)
{
    public async Task Change(Guid actor,Guid id,IndividualChangeCommand command,CancellationToken ct)
    {
        await rules.Student(actor,command.StudentId,true,ct);
        if(command.RequestId==Guid.Empty)throw Error("Потрібен ключ запиту.");
        var payload=$"{id}|{command.NewStartsAt:O}";
        await using var tx=await db.Database.BeginTransactionAsync(ct);var user=await rules.LockUser(command.StudentId,ct);
        var receipt=await db.Receipts.SingleOrDefaultAsync(x=>x.StudentId==user.Id && x.Scope=="individual.change" && x.RequestId==command.RequestId,ct);
        if(receipt!=null){if(receipt.PayloadHash!=MathHub.Infrastructure.Security.IdentityService.Hash(payload))throw Error("Ключ запиту використаний з іншими даними.",ErrorKind.Conflict);return;}
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610051)",ct);
        var lesson=await db.Lessons.FromSqlInterpolated($"SELECT * FROM learning.lessons WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct)??throw Error("Заняття не знайдено.",ErrorKind.NotFound);
        var group=await db.Groups.SingleAsync(g=>g.Id==lesson.GroupId,ct);var course=await db.Courses.SingleAsync(c=>c.Id==group.CourseId,ct);
        var enrollment=await db.Enrollments.SingleOrDefaultAsync(e=>e.GroupId==group.Id && e.StudentId==user.Id && e.Status=="Active",ct)??throw Error("Ви не записані на це заняття.",ErrorKind.Forbidden);
        if(course.Format!="Individual" || lesson.Status!="Scheduled" || lesson.StartsAt<=rules.Now)throw Error("Змінювати можна лише майбутнє індивідуальне заняття.");
        if(command.NewStartsAt is DateTimeOffset next)
        {
            if(next<rules.Now.AddMinutes(15) || next>rules.Now.AddYears(1))throw Error("Оберіть майбутній час щонайменше через 15 хвилин.");
            var end=next.AddMinutes(lesson.DurationMinutes);
            if(await db.Lessons.AnyAsync(l=>l.Id!=id && l.Status=="Scheduled" && (l.TeacherId==lesson.TeacherId || l.GroupId==group.Id) && l.StartsAt<end && l.StartsAt.AddMinutes(l.DurationMinutes)>next,ct))throw Error("Обраний час зайнятий.",ErrorKind.Conflict);
        }
        var free=IndividualCancellation.IsFree(lesson.StartsAt,rules.Now);
        if(!free)
        {
            user.Balance-=enrollment.PriceSnapshot;
            db.Ledger.Add(new(){StudentId=user.Id,ActorId=actor,LessonId=id,RequestId=command.RequestId,Kind="LateCancellation",Amount=-enrollment.PriceSnapshot,Description="Пізнє скасування індивідуального заняття: "+lesson.Title,CreatedAt=rules.Now});
            if(user.Balance<enrollment.PriceSnapshot)user.LowBalanceSince??=rules.Now;
        }
        lesson.Status="Cancelled";
        if(command.NewStartsAt is DateTimeOffset newStart)db.Lessons.Add(new(){GroupId=group.Id,TeacherId=lesson.TeacherId,Title=lesson.Title,StartsAt=newStart.ToUniversalTime(),DurationMinutes=lesson.DurationMinutes,MeetingUrl=lesson.MeetingUrl,Format=lesson.Format,StudyMode=lesson.StudyMode,Location=lesson.Location});
        db.Receipts.Add(new(){StudentId=user.Id,Scope="individual.change",RequestId=command.RequestId,PayloadHash=MathHub.Infrastructure.Security.IdentityService.Hash(payload),ResponseJson="{}"});
        await rules.Notify(user.Id,$"individual:{command.RequestId}",command.NewStartsAt.HasValue?"Заняття перенесено":"Заняття скасовано",free?"Зміна виконана без оплати.":"До початку залишалося менше 12 годин. Вартість заняття списано; для винятку зверніться до підтримки.",ct);
        rules.Audit(actor,"individual.change",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task Waive(Guid actor,Guid chargeId,string reason,CancellationToken ct)
    {
        reason=Text(reason,1000,"Підтверджена причина винятку");
        var charge=await db.Ledger.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==chargeId && x.Kind=="LateCancellation",ct)??throw Error("Списання не знайдено.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);var user=await rules.LockUser(charge.StudentId,ct);
        if(await db.Ledger.AnyAsync(x=>x.StudentId==user.Id && x.LessonId==charge.LessonId && x.Kind=="CancellationRefund",ct))return;
        user.Balance-=charge.Amount;
        var required=await db.Enrollments.Where(e=>e.StudentId==user.Id && e.Status=="Active").Select(e=>(decimal?)e.PriceSnapshot).MaxAsync(ct)??0;
        if(user.Balance>=required)user.LowBalanceSince=null;
        db.Ledger.Add(new(){StudentId=user.Id,ActorId=actor,LessonId=charge.LessonId,RequestId=Guid.NewGuid(),Kind="CancellationRefund",Amount=-charge.Amount,Description="Підтримка підтвердила виняток: "+reason,CreatedAt=rules.Now});
        await rules.Notify(user.Id,$"exception:{chargeId}","Повернення за скасоване заняття",reason,ct);rules.Audit(actor,"individual.exception",chargeId);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
