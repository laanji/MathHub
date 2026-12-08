using System.Security.Claims;
using System.Text.Json;
using MathHub.Infrastructure.Assessment;
using MathHub.Infrastructure.Groups;
using MathHub.Infrastructure.Integration;
using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Assessment.Domain;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Api.Endpoints;
public sealed record ModerationCommand(bool Hidden,string Reason);
public sealed record DocumentCommand(Guid UploadId,string Title);
public sealed record StayCommand(Guid StudentId);
public sealed record DocumentDecision(bool Accepted,string Reason);
public sealed class SchoolEndpointsMarker;
public static class SchoolEndpoints
{
    static Guid Actor(HttpContext c)=>Guid.Parse(c.User.FindFirstValue("sub")!);
    public static void MapSchool(this WebApplication app)
    {
        app.MapGet("/api/certificates/verify/{code}",async(string code,MathHubDbContext db,CancellationToken ct)=>{
            if(code.Length!=32 || !code.All(Uri.IsHexDigit))return Results.NotFound();
            var row=await db.Certificates.AsNoTracking().SingleOrDefaultAsync(x=>x.Code==code.ToUpperInvariant(),ct);
            return row==null?Results.NotFound():Results.Ok(new{valid=true,row.Code,row.ModuleTitle,row.InitialScore,row.FinalScore,gain=row.FinalScore-row.InitialScore,row.Rank,row.IssuedAt});
        }).RequireRateLimiting("auth");
        app.MapGet("/api/course-filters",async(MathHubDbContext db,CancellationToken ct)=>await db.AgeCohorts.AsNoTracking().Where(c=>c.Revision==db.CohortPolicies.Select(p=>p.Version).Single()).OrderBy(c=>c.MinAge).Select(c=>new{c.Id,c.Name,c.MinAge,c.MaxAge}).ToListAsync(ct));
        app.MapGet("/api/teachers/{id:guid}/reviews",async(Guid id,CommunityService service,CancellationToken ct)=>await service.PublicReviews(id,ct));
        var school=app.MapGroup("/api/school").RequireAuthorization();
        school.MapGet("/settings",async(SchoolSettingsService s,CancellationToken ct)=>await s.Get(ct));
        school.MapGet("/students/{id:guid}/overview",async(Guid id,HttpContext c,MathHubDbContext db,IntegrationService rules,AssessmentService assessments,ModuleService modules,CancellationToken ct)=>{
            await rules.Student(Actor(c),id,false,ct);
            var tests=await db.Tests.AsNoTracking().Where(t=>t.StudentId==id && t.Status=="Completed").OrderByDescending(t=>t.CompletedAt).Take(50).ToListAsync(ct);
            var challenges=new List<Guid>();foreach(var test in tests.Where(t=>t.Kind=="Entry"))if(await assessments.CanChallenge(id,test.Id,ct))challenges.Add(test.Id);
            return new{tests,challenges,enrollments=await db.Enrollments.AsNoTracking().Where(e=>e.StudentId==id && e.Status=="Active").ToListAsync(ct),modules=await modules.StudentModules(Actor(c),id,ct),certificates=await db.Certificates.AsNoTracking().Where(x=>x.StudentId==id).OrderByDescending(x=>x.IssuedAt).ToListAsync(ct)};
        }).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapGet("/students/{id:guid}/boards",async(Guid id,HttpContext c,CommunityService s,CancellationToken ct)=>await s.Boards(Actor(c),id,ct)).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapPut("/students/{id:guid}/league",async(Guid id,LeagueCommand r,HttpContext c,CommunityService s,CancellationToken ct)=>{await s.SetLeague(Actor(c),id,r,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapGet("/students/{id:guid}/reviews",async(Guid id,HttpContext c,CommunityService s,CancellationToken ct)=>await s.ReviewOptions(Actor(c),id,ct)).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapPut("/students/{id:guid}/reviews",async(Guid id,ReviewCommand r,HttpContext c,CommunityService s,CancellationToken ct)=>{await s.SaveReview(Actor(c),id,r,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapPost("/tests/{id:guid}/challenge",async(Guid id,HttpContext c,AssessmentService s,CancellationToken ct)=>await s.StartChallenge(Actor(c),id,ct)).RequireAuthorization(p=>p.RequireRole("Student"));
        school.MapPost("/modules/{id:guid}/exit",async(Guid id,HttpContext c,AssessmentService s,CancellationToken ct)=>await s.StartExit(Actor(c),id,ct)).RequireAuthorization(p=>p.RequireRole("Student"));
        school.MapGet("/certificates/{id:guid}/pdf",async(Guid id,HttpContext c,MathHubDbContext db,IntegrationService rules,CancellationToken ct)=>{
            var row=await db.Certificates.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)??throw Error("Сертифікат не знайдено.",ErrorKind.NotFound);
            await rules.Student(Actor(c),row.StudentId,false,ct);c.Response.Headers.CacheControl="no-store";
            return Results.File(CertificatePdf.Create(row),"application/pdf","MathHub-"+row.Code+".pdf");
        }).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapGet("/students/{id:guid}/groups",async(Guid id,HttpContext c,MathHubDbContext db,IntegrationService rules,CancellationToken ct)=>{
            await rules.Student(Actor(c),id,false,ct);var courses=await db.Enrollments.Where(e=>e.StudentId==id && e.Status=="Active").Select(e=>e.CourseId).ToListAsync(ct);
            return await db.Groups.AsNoTracking().Where(g=>courses.Contains(g.CourseId) && !g.Archived).Select(g=>new{g.Id,g.CourseId,g.Slot,g.AgeCohort,activeCount=db.Enrollments.Count(e=>e.GroupId==g.Id && e.Status=="Active")}).ToListAsync(ct);
        }).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapPost("/modules/{id:guid}/stay",async(Guid id,StayCommand r,HttpContext c,MathHubDbContext db,IntegrationService rules,CancellationToken ct)=>{
            await rules.Student(Actor(c),r.StudentId,false,ct);
            var module=await db.LearningModules.SingleOrDefaultAsync(m=>m.Id==id,ct)??throw Error("Модуль не знайдено.");
            if(!await db.Tests.AnyAsync(t=>t.ModuleId==id && t.StudentId==r.StudentId && t.Kind=="Exit" && t.Status=="Completed",ct) || !await db.Enrollments.AnyAsync(e=>e.GroupId==module.GroupId && e.StudentId==r.StudentId && e.Status=="Active",ct))throw Error("Залишитися можна у своїй чинній групі після підсумкового тесту.",ErrorKind.Forbidden);
            if(await db.Groups.AnyAsync(g=>g.Id==module.GroupId && g.Archived,ct))throw Error("Групу завершено й архівовано. Оберіть іншу групу.");
            rules.Audit(Actor(c),"group.stay",module.GroupId);await rules.Notify(r.StudentId,$"module:{id}:stay","Продовжуємо навчання","Ви обрали залишитися в поточній групі.",ct);await db.SaveChangesAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapPost("/modules/{id:guid}/regroup",async(Guid id,AutoTransferCommand r,HttpContext c,GroupTransferService s,CancellationToken ct)=>{await s.AutoMove(Actor(c),id,r,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        school.MapPost("/groups/transfer",async(TransferCommand r,HttpContext c,GroupTransferService s,CancellationToken ct)=>{await s.Move(Actor(c),r,c.User.IsInRole("Administrator"),ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Student","Parent","Administrator"));
        school.MapPost("/lessons/{id:guid}/change",async(Guid id,IndividualChangeCommand r,HttpContext c,IndividualLessonService s,CancellationToken ct)=>{await s.Change(Actor(c),id,r,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Student","Parent"));
        var teaching=school.MapGroup("/teacher").RequireAuthorization(p=>p.RequireRole("Teacher"));
        teaching.MapGet("/overview",async(HttpContext c,MathHubDbContext db,IntegrationService rules,ModuleService modules,CancellationToken ct)=>{var teacher=await db.Teachers.SingleOrDefaultAsync(t=>t.UserId==Actor(c) && t.Active,ct)??throw Error("Профіль не знайдено.",ErrorKind.Forbidden);return new{teacher,courses=await db.Courses.AsNoTracking().Where(co=>co.TeacherId==teacher.Id).ToListAsync(ct),modules=teacher.Verified?await modules.Mine(Actor(c),ct):Array.Empty<object>(),documents=await db.TeacherDocuments.AsNoTracking().Where(d=>d.TeacherId==teacher.Id).ToListAsync(ct)};});
        teaching.MapPut("/courses/{id:guid}",async(Guid id,CatalogCourseCommand r,HttpContext c,CourseCatalogService s,CancellationToken ct)=>await s.Save(Actor(c),id,r,ct));
        teaching.MapPut("/profile",async(TeacherProfileCommand r,HttpContext c,MathHubDbContext db,CourseCatalogService s,CancellationToken ct)=>{var teacher=await db.Teachers.SingleOrDefaultAsync(t=>t.UserId==Actor(c),ct)??throw Error("Профіль не знайдено.");await s.SaveTeacher(Actor(c),teacher.Id,r,false,ct);return Results.NoContent();});
        teaching.MapPost("/modules",async(ModuleCommand r,HttpContext c,ModuleService s,CancellationToken ct)=>{await s.Create(Actor(c),r,ct);return Results.NoContent();});
        teaching.MapPost("/modules/{id:guid}/close",async(Guid id,HttpContext c,ModuleService s,CancellationToken ct)=>{await s.Close(Actor(c),id,ct);return Results.NoContent();});
        // An invited unverified teacher must be able to submit documents before teaching is enabled.
        teaching.MapPost("/documents",async(DocumentCommand r,HttpContext c,MathHubDbContext db,IntegrationService rules,CancellationToken ct)=>{
            var teacher=await db.Teachers.SingleOrDefaultAsync(t=>t.UserId==Actor(c) && t.Active,ct)??throw Error("Профіль викладача не знайдено.",ErrorKind.Forbidden);
            var upload=await db.Uploads.SingleOrDefaultAsync(f=>f.Id==r.UploadId && f.OwnerId==Actor(c),ct)??throw Error("Завантажте власний документ.",ErrorKind.Forbidden);
            if(await db.TeacherDocuments.AnyAsync(d=>d.TeacherId==teacher.Id && d.UploadId==upload.Id,ct))return Results.NoContent();
            db.TeacherDocuments.Add(new(){TeacherId=teacher.Id,UploadId=upload.Id,Title=Text(r.Title,150,"Назва документа"),CreatedAt=rules.Now});rules.Audit(Actor(c),"teacher.document",upload.Id);await db.SaveChangesAsync(ct);return Results.NoContent();
        });
        teaching.MapGet("/documents",async(HttpContext c,MathHubDbContext db,CancellationToken ct)=>await (from d in db.TeacherDocuments join t in db.Teachers on d.TeacherId equals t.Id where t.UserId==Actor(c) select d).AsNoTracking().ToListAsync(ct));
        var management=school.MapGroup("/management").RequireAuthorization(p=>p.RequireRole("Administrator"));
        management.MapGet("/overview",async(MathHubDbContext db,SchoolSettingsService settings,CancellationToken ct)=>new{settings=await settings.Get(ct),cohorts=await db.AgeCohorts.Where(c=>c.Revision==db.CohortPolicies.Select(p=>p.Version).Single()).ToListAsync(ct),members=await db.Enrollments.AsNoTracking().Where(e=>e.Status=="Active").Select(e=>new{e.Id,e.StudentId,e.GroupId,e.CourseId,name=db.Accounts.Where(u=>u.Id==e.StudentId).Select(u=>u.DisplayName).Single()}).ToListAsync(ct),reviews=await db.TeacherReviews.AsNoTracking().OrderByDescending(r=>r.CreatedAt).Take(200).ToListAsync(ct),documents=await (from d in db.TeacherDocuments join t in db.Teachers on d.TeacherId equals t.Id select new{d.Id,d.UploadId,d.Title,d.Status,d.Decision,teacher=t.DisplayName}).ToListAsync(ct)});
        management.MapPut("/settings",async(SchoolSettingsRow r,HttpContext c,SchoolSettingsService s,IntegrationService rules,CancellationToken ct)=>{await s.Save(Actor(c),r,rules,ct);return Results.NoContent();});
        management.MapPost("/slots",async(ReserveSlotCommand r,HttpContext c,GroupTransferService s,CancellationToken ct)=>{await s.CreateSlot(Actor(c),r,ct);return Results.NoContent();});
        management.MapPut("/teachers/{id:guid}/profile",async(Guid id,TeacherProfileCommand r,HttpContext c,CourseCatalogService s,CancellationToken ct)=>{await s.SaveTeacher(Actor(c),id,r,true,ct);return Results.NoContent();});
        management.MapPut("/reviews/{id:guid}",async(Guid id,ModerationCommand r,HttpContext c,MathHubDbContext db,IntegrationService rules,CancellationToken ct)=>{var row=await db.TeacherReviews.SingleOrDefaultAsync(x=>x.Id==id,ct)??throw Error("Відгук не знайдено.");row.Hidden=r.Hidden;row.ModerationReason=r.Hidden?Text(r.Reason,1000,"Причина приховування"):"";rules.Audit(Actor(c),"review.moderate",id);await db.SaveChangesAsync(ct);return Results.NoContent();});
        management.MapPut("/documents/{id:guid}",async(Guid id,DocumentDecision r,HttpContext c,MathHubDbContext db,IntegrationService rules,CancellationToken ct)=>{
            await using var tx=await db.Database.BeginTransactionAsync(ct);var row=await db.TeacherDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct)??throw Error("Документ не знайдено.");row.Status=r.Accepted?"Accepted":"Rejected";row.Decision=Text(r.Reason,1000,"Результат перевірки");row.ReviewedBy=Actor(c);row.ReviewedAt=rules.Now;
            var teacher=await db.Teachers.SingleAsync(t=>t.Id==row.TeacherId,ct);teacher.Qualification=row.Decision;
            teacher.Verified=r.Accepted || await db.TeacherDocuments.AnyAsync(d=>d.TeacherId==teacher.Id && d.Id!=id && d.Status=="Accepted",ct);
            rules.Audit(Actor(c),"teacher.document-review",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Results.NoContent();
        });
        school.MapGet("/support/cancellations",async(MathHubDbContext db,CancellationToken ct)=>await db.Ledger.Where(l=>l.Kind=="LateCancellation").OrderByDescending(l=>l.CreatedAt).Take(100).Select(l=>new{l.Id,l.StudentId,l.Description,l.Amount,l.CreatedAt,refunded=db.Ledger.Any(r=>r.StudentId==l.StudentId && r.LessonId==l.LessonId && r.Kind=="CancellationRefund")}).ToListAsync(ct)).RequireAuthorization(p=>p.RequireRole("Support","Administrator"));
        school.MapPost("/support/cancellations/{id:guid}/waive",async(Guid id,TextCommand r,HttpContext c,IndividualLessonService s,CancellationToken ct)=>{await s.Waive(Actor(c),id,r.Text,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Support","Administrator"));
    }
}
