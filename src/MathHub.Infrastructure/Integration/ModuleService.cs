using MathHub.Infrastructure.Persistence;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Infrastructure.Integration;
public sealed record ModuleCommand(Guid GroupId,string Title,DateTimeOffset StartsAt,DateTimeOffset EndsAt);
public sealed class ModuleService(MathHubDbContext db,IntegrationService rules)
{
    public async Task<object> Mine(Guid actor,CancellationToken ct)
    {
        var teacher=await rules.Teacher(actor,ct);
        return await (from m in db.LearningModules join g in db.Groups on m.GroupId equals g.Id where g.TeacherId==teacher.Id orderby m.EndsAt descending select m).AsNoTracking().ToListAsync(ct);
    }
    public async Task Create(Guid actor,ModuleCommand command,CancellationToken ct)
    {
        var teacher=await rules.Teacher(actor,ct);
        var duration=command.EndsAt-command.StartsAt;
        if(duration.TotalDays is <60 or >93 || command.EndsAt>rules.Now.AddYears(1))throw Error("Навчальний модуль триває 2–3 місяці (60–93 доби).");
        var title=Text(command.Title,150,"Назва модуля");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var group=await db.Groups.FromSqlInterpolated($"SELECT * FROM groups.cohort_groups WHERE id={command.GroupId} FOR UPDATE").SingleOrDefaultAsync(ct) ?? throw Error("Групу не знайдено.");
        if(group.TeacherId!=teacher.Id || group.Archived)throw Error("Групу вам не призначено.",ErrorKind.Forbidden);
        if(await db.LearningModules.AnyAsync(m=>m.GroupId==group.Id && m.Status=="Open",ct))throw Error("У групи вже є відкритий модуль.",ErrorKind.Conflict);
        var participants=await db.Enrollments.Where(e=>e.GroupId==group.Id && e.Status=="Active").ToListAsync(ct);
        var course=await db.Courses.SingleAsync(c=>c.Id==group.CourseId,ct);
        if(participants.Count<(course.Format=="Individual"?1:3))throw Error("Групу ще не сформовано.");
        var module=new LearningModuleRow{GroupId=group.Id,Title=title,StartsAt=command.StartsAt.ToUniversalTime(),EndsAt=command.EndsAt.ToUniversalTime()};db.LearningModules.Add(module);
        foreach(var p in participants){var score=await db.Accounts.Where(u=>u.Id==p.StudentId).Select(u=>u.MathScore).SingleAsync(ct);db.ModuleParticipants.Add(new(){ModuleId=module.Id,StudentId=p.StudentId,InitialScore=score??p.ScoreAtEntry});}
        rules.Audit(actor,"module.create",module.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task Close(Guid actor,Guid id,CancellationToken ct)
    {
        var teacher=await rules.Teacher(actor,ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var module=await db.LearningModules.FromSqlInterpolated($"SELECT * FROM learning.modules WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct) ?? throw Error("Модуль не знайдено.");
        if(!await db.Groups.AnyAsync(g=>g.Id==module.GroupId && g.TeacherId==teacher.Id,ct))throw Error("Модуль іншого викладача.",ErrorKind.Forbidden);
        if(module.Status=="Closed")return;
        if(module.EndsAt>rules.Now)throw Error("Строк навчального модуля ще не завершився.");
        if(await db.Lessons.AnyAsync(l=>l.GroupId==module.GroupId && l.Status=="Scheduled" && l.StartsAt<=module.EndsAt,ct))throw Error("Спочатку завершіть або скасуйте заплановані заняття модуля.");
        module.Status="Closed";module.ClosedAt=rules.Now;
        foreach(var student in await db.ModuleParticipants.Where(p=>p.ModuleId==id).Select(p=>p.StudentId).ToListAsync(ct))await rules.Notify(student,$"module:{id}:closed","Доступний підсумковий тест",module.Title+". Відкрийте Прогрес, щоб виміряти результат і отримати сертифікат.",ct);
        rules.Audit(actor,"module.close",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<object> StudentModules(Guid actor,Guid student,CancellationToken ct)
    {
        await rules.Student(actor,student,false,ct);
        return await (from p in db.ModuleParticipants join m in db.LearningModules on p.ModuleId equals m.Id join g in db.Groups on m.GroupId equals g.Id join c in db.Courses on g.CourseId equals c.Id where p.StudentId==student orderby m.EndsAt descending select new{m.Id,m.GroupId,m.Title,m.Status,m.StartsAt,m.EndsAt,p.InitialScore,courseId=c.Id,courseTitle=c.Title,slotsJson=c.SlotsJson,test=db.Tests.Where(t=>t.ModuleId==m.Id && t.StudentId==student && t.Kind=="Exit").Select(t=>new{t.Id,t.Status,t.Score,t.BaselineScore}).FirstOrDefault()}).ToListAsync(ct);
    }
}
