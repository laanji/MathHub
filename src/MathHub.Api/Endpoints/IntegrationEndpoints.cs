using System.Security.Claims;
using System.Text.Json;
using MathHub.Infrastructure.Integration;
using MathHub.Infrastructure.Persistence;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Api.Endpoints;
public sealed record WalletCommand(decimal Amount, Guid RequestId, string Scenario);
public sealed record TextCommand(string Text);
public sealed record ProfileCommand(string DisplayName);
public sealed record PasswordCommand(string CurrentPassword, string NewPassword);
public sealed record EmailCommand(string Email);
public sealed record AccessCommand(string Token, string? Password);
public sealed record InviteCommand(string Email, string DisplayName, string Subject, Guid? ProfileId, string Role);
public sealed record VerifyTeacherCommand(bool Verified, bool Active, string Qualification);
public sealed record AssignTeacherCommand(Guid TeacherId);
public sealed record CourseCommand(string Title, string Description, string Context, decimal PricePerLesson, string[] Slots, bool Active, Guid? TeacherId=null, string Format="Group",string StudyMode="Online",int WeeklyLessons=2,string Purpose="Foundation",int MinAge=5,int MaxAge=100,decimal? ComparisonPrice=null,string Location="");
public sealed record AttendanceCommand(Guid StudentId, bool Present);
public sealed record TicketCommand(string Subject, string Text);
public sealed record ReplyCommand(string Text, string? Status, string? Priority);
public sealed record UploadCommand(string Name, string Base64);
public sealed record PracticeCommand(Dictionary<Guid,string> Answers);
public sealed record DailyCommand(int Answer);

public static class IntegrationEndpoints
{
    static Guid User(HttpContext c) => Guid.Parse(c.User.FindFirstValue("sub")!);
    static bool Staff(HttpContext c) => c.User.IsInRole("Administrator") || c.User.IsInRole("Support");
    public static void MapIntegration(this WebApplication app)
    {
        app.MapGet("/api/practice", async (MathHubDbContext db, CancellationToken ct) => {
            var questions = await db.Questions.AsNoTracking().Where(x=>x.Active && x.AnswerType=="SingleChoice" && x.Context=="intermediate").OrderBy(x=>x.Id).Take(5).ToListAsync(ct);
            return questions.Select(q=>new {q.Id,q.Text,q.Topic,options=JsonSerializer.Deserialize<string[]>(q.OptionsJson)});
        });
        app.MapPost("/api/practice", async (PracticeCommand r, MathHubDbContext db, CancellationToken ct) => {
            var questions = await db.Questions.AsNoTracking().Where(x=>x.Active && x.AnswerType=="SingleChoice" && x.Context=="intermediate").OrderBy(x=>x.Id).Take(5).ToListAsync(ct);
            if(r.Answers is null || r.Answers.Count!=5 || questions.Any(q=>!r.Answers.ContainsKey(q.Id))) throw Error("Дайте відповідь на всі 5 завдань.");
            return new {correct=questions.Count(q=>r.Answers[q.Id]==q.CorrectAnswer),total=5};
        });
        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/resend", async (EmailCommand r, MathHubDbContext db, AccountService s, CancellationToken ct) => {
            var user=await db.Accounts.SingleOrDefaultAsync(u=>u.Email==(r.Email??"").Trim().ToLowerInvariant() && !u.EmailConfirmed,ct);
            if(user!=null) await s.Issue(user.Id,"Verify",ct);
            return Results.Ok(new {message="Якщо email очікує підтвердження, ми надіслали нове посилання."});
        }).RequireRateLimiting("auth");
        auth.MapPost("/forgot", async (EmailCommand r, AccountService s, CancellationToken ct) => { await s.RequestReset(r.Email, ct); return Results.Ok(new { message = "Якщо активний акаунт існує, одноразове посилання надіслано." }); }).RequireRateLimiting("auth");
        auth.MapPost("/access", async (AccessCommand r, AccountService s, CancellationToken ct) => { await s.Consume(r.Token, r.Password, ct); return Results.NoContent(); }).RequireRateLimiting("auth");
        auth.MapPut("/profile", async (ProfileCommand r, HttpContext c, MathHubDbContext db, CancellationToken ct) => { var u = await db.Accounts.SingleAsync(x => x.Id == User(c), ct); u.DisplayName = Text(r.DisplayName, 100, "ПІБ"); await db.SaveChangesAsync(ct); return Results.NoContent(); }).RequireAuthorization();
        auth.MapPost("/password", async (PasswordCommand r, HttpContext c, AccountService s, CancellationToken ct) => { await s.ChangePassword(User(c), r.CurrentPassword, r.NewPassword, ct); return Results.NoContent(); }).RequireAuthorization().RequireRateLimiting("auth");
        var learning = app.MapGroup("/api/learning").RequireAuthorization();
        learning.MapGet("/students/{id:guid}", async (Guid id, HttpContext c, LearningService s, CancellationToken ct) => await s.StudentOverview(User(c), id, ct));
        learning.MapPost("/homework/{id:guid}/submissions", async (Guid id, SubmitHomework r, HttpContext c, LearningService s, CancellationToken ct) => await s.Submit(User(c), id, r, ct)).RequireAuthorization(p => p.RequireRole("Student"));
        learning.MapPost("/files", async (UploadCommand r, HttpContext c, MathHubDbContext db, CancellationToken ct) =>
        {
            if (r.Base64 == null || r.Base64.Length > 14_000_000) throw Error("Максимальний розмір файла — 10 МБ.");
            byte[] bytes; try { bytes = Convert.FromBase64String(r.Base64); } catch (FormatException) { throw Error("Файл пошкоджено."); }
            if (bytes.Length == 0 || bytes.Length > 10 * 1024 * 1024) throw Error("Файл має містити від 1 байта до 10 МБ.");
            var name = Path.GetFileName(r.Name ?? ""); var ext = Path.GetExtension(name).ToLowerInvariant();
            var type = FileValidation.ContentType(name, bytes);
            if (await db.Uploads.Where(x => x.OwnerId == User(c)).SumAsync(x => (long)x.Content.Length, ct) + bytes.Length > 100 * 1024 * 1024) throw Error("Ліміт файлів акаунта — 100 МБ.");
            var f = new UploadRow { OwnerId = User(c), Name = Text(name, 150, "Назва файла"), ContentType = type, Content = bytes, CreatedAt = DateTimeOffset.UtcNow }; db.Uploads.Add(f); await db.SaveChangesAsync(ct); return Results.Ok(new { f.Id, f.Name });
        }).RequireAuthorization(p => p.RequireRole("Student", "Teacher"));
        learning.MapGet("/files/{id:guid}", async (Guid id, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) =>
        {
            var uid = User(c); var f = await db.Uploads.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("Файл не знайдено.", ErrorKind.NotFound);
            if (f.OwnerId != uid && !(c.User.IsInRole("Administrator") && await db.TeacherDocuments.AnyAsync(d=>d.UploadId==id,ct)))
            {
                var submission = await db.Submissions.FirstOrDefaultAsync(x => x.FileId == id, ct) ?? throw Error("Доступ заборонено.", ErrorKind.Forbidden);
                var hw = await db.Homeworks.SingleAsync(x => x.Id == submission.HomeworkId, ct);
                if (c.User.IsInRole("Teacher")) await rules.TeacherLesson(uid, hw.LessonId, ct);
                else { await rules.Student(uid, submission.StudentId, false, ct); var lesson = await db.Lessons.SingleAsync(x => x.Id == hw.LessonId, ct); await rules.Access(submission.StudentId, lesson.GroupId, ct,lesson.StartsAt); }
            }
            c.Response.Headers.CacheControl = "no-store"; c.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(f.Content, f.ContentType, f.Name);
        });
        var teacher = app.MapGroup("/api/teacher").RequireAuthorization(p => p.RequireRole("Teacher"));
        teacher.MapGet("/overview", async (HttpContext c, LearningService s, CancellationToken ct) => await s.TeacherOverview(User(c), ct));
        teacher.MapPost("/lessons", async (LessonCommand r, HttpContext c, LearningService s, CancellationToken ct) => await s.SaveLesson(User(c), null, r, ct));
        teacher.MapPut("/lessons/{id:guid}", async (Guid id, LessonCommand r, HttpContext c, LearningService s, CancellationToken ct) => await s.SaveLesson(User(c), id, r, ct));
        teacher.MapPost("/lessons/{id:guid}/attendance", async (Guid id, AttendanceCommand r, HttpContext c, LearningService s, CancellationToken ct) => { await s.MarkAttendance(User(c), id, r.StudentId, r.Present, ct); return Results.NoContent(); });
        teacher.MapPost("/lessons/{id:guid}/cancel", async (Guid id, HttpContext c, LearningService s, CancellationToken ct) => { await s.CancelLesson(User(c), id, ct); return Results.NoContent(); });
        teacher.MapPost("/lessons/{id:guid}/homework", async (Guid id, HomeworkCommand r, HttpContext c, LearningService s, CancellationToken ct) => await s.CreateHomework(User(c), id, r, ct));
        teacher.MapPut("/submissions/{id:guid}/grade", async (Guid id, GradeCommand r, HttpContext c, LearningService s, CancellationToken ct) => { await s.Grade(User(c), id, r, ct); return Results.NoContent(); });
        teacher.MapPut("/lessons/{id:guid}/recording", async (Guid id, TextCommand r, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) => { var l = await rules.TeacherLesson(User(c), id, ct); if (l.StartsAt > rules.Now || l.Status == "Cancelled") throw Error("Запис додається до проведеного заняття."); l.RecordingUrl = Url(r.Text); await db.SaveChangesAsync(ct); return Results.NoContent(); });
        var portal = app.MapGroup("/api/portal").RequireAuthorization();
        portal.MapPost("/students/{id:guid}/group-consent", async (Guid id, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) => {
            await rules.Student(User(c),id,true,ct);
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var user=await rules.LockUser(id,ct);
            if(user.WaitingSince is null || user.WaitingSince>rules.Now.AddDays(-7)) throw Error("Розширений підбір доступний після 7 діб очікування з моменту діагностики.");
            user.ExtendedGroupConsent=true;await db.SaveChangesAsync(ct);
            // Course locks serialize this operation with reservations and payment confirmation.
            var courseIds=await db.Enrollments.Where(e=>e.StudentId==id && e.Status=="Active").OrderBy(e=>e.CourseId).Select(e=>e.CourseId).Distinct().ToListAsync(ct);
            foreach(var courseId in courseIds) {
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.courses WHERE id={courseId} FOR UPDATE",ct);
                var groups=await db.Groups.Where(g=>g.CourseId==courseId && !g.Archived && g.DeltaLimit==5 && db.Enrollments.Any(e=>e.GroupId==g.Id && e.StudentId==id && e.Status=="Active")).ToListAsync(ct);
                foreach(var cohort in groups) {
                    var members=await (from e in db.Enrollments join u in db.Accounts on e.StudentId equals u.Id where e.GroupId==cohort.Id && (e.Status=="Active" || e.Status=="Reserved" && e.ReservedUntil>rules.Now) select u).ToListAsync(ct);
                    if(members.All(u=>u.ExtendedGroupConsent && u.WaitingSince<=rules.Now.AddDays(-7))) cohort.DeltaLimit=10;
                }
            }
            rules.Audit(User(c),"group.extended-consent",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Results.NoContent();
        });
        portal.MapGet("/students/{id:guid}/wallet", async (Guid id, HttpContext c, PlatformService s, CancellationToken ct) => await s.Wallet(User(c), id, ct));
        portal.MapPost("/students/{id:guid}/wallet", async (Guid id, WalletCommand r, HttpContext c, PlatformService s, CancellationToken ct) => { await s.TopUp(User(c), id, r.Amount, r.RequestId, r.Scenario, ct); return Results.NoContent(); });
        portal.MapGet("/students/{id:guid}/progress", async (Guid id, HttpContext c, PlatformService s, CancellationToken ct) => await s.Progress(User(c), id, ct));
        portal.MapGet("/daily", async (HttpContext c, PlatformService s, CancellationToken ct) => await s.Daily(User(c), ct)).RequireAuthorization(p => p.RequireRole("Student"));
        portal.MapPost("/daily", async (DailyCommand r, HttpContext c, PlatformService s, CancellationToken ct) => await s.AnswerDaily(User(c), r.Answer, ct)).RequireAuthorization(p => p.RequireRole("Student"));
        portal.MapGet("/notifications", async (HttpContext c, MathHubDbContext db, CancellationToken ct) => await db.Notices.AsNoTracking().Where(x => x.UserId == User(c)).OrderByDescending(x => x.CreatedAt).Take(100).Select(x => new { x.Id, x.Title, x.Body, x.Read, x.CreatedAt }).ToListAsync(ct));
        portal.MapPut("/notifications/{id:guid}/read", async (Guid id, HttpContext c, MathHubDbContext db, CancellationToken ct) => { await db.Notices.Where(x => x.Id == id && x.UserId == User(c)).ExecuteUpdateAsync(x => x.SetProperty(n => n.Read, true), ct); return Results.NoContent(); });
        portal.MapGet("/tickets", async (HttpContext c, PlatformService s, CancellationToken ct) => await s.Tickets(User(c), Staff(c), ct));
        portal.MapPost("/tickets", async (TicketCommand r, HttpContext c, PlatformService s, CancellationToken ct) => await s.OpenTicket(User(c), r.Subject, r.Text, ct));
        portal.MapPost("/tickets/{id:guid}/reply", async (Guid id, ReplyCommand r, HttpContext c, PlatformService s, CancellationToken ct) => { await s.Reply(User(c), Staff(c), id, r.Text, r.Status, r.Priority, ct); return Results.NoContent(); });
        portal.MapGet("/support/users/{id:guid}", async (Guid id, MathHubDbContext db, CancellationToken ct) => new { profile = await db.Accounts.Where(x => x.Id == id).Select(x => new { x.Id, x.DisplayName, x.Email, x.Role, x.Balance, x.IsActive }).SingleOrDefaultAsync(ct), payments = await db.Ledger.Where(x => x.StudentId == id).OrderByDescending(x => x.CreatedAt).Take(50).ToListAsync(ct) }).RequireAuthorization(p => p.RequireRole("Support", "Administrator"));
        var admin = app.MapGroup("/api/management").RequireAuthorization(p => p.RequireRole("Administrator"));
        admin.MapGet("/overview", async (MathHubDbContext db, CancellationToken ct) => new { courses = await db.Courses.AsNoTracking().ToListAsync(ct), teachers = await db.Teachers.AsNoTracking().ToListAsync(ct), groups = await (from g in db.Groups join co in db.Courses on g.CourseId equals co.Id select new { g.Id, g.CourseId, courseTitle = co.Title, capacity = co.Format == "Individual" ? 1 : 5, g.TeacherId, g.Slot, g.Archived, g.AgeCohort, activeCount = db.Enrollments.Count(e => e.GroupId == g.Id && e.Status == "Active") }).ToListAsync(ct) });
        admin.MapPost("/invitations", async (InviteCommand r, HttpContext c, AccountService s, CancellationToken ct) => { await s.Invite(User(c), r.Email, r.DisplayName, r.Subject, r.ProfileId, r.Role, ct); return Results.NoContent(); });
        admin.MapPut("/teachers/{id:guid}", async (Guid id, VerifyTeacherCommand r, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) =>
        {
            var t = await db.Teachers.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("Викладача не знайдено.");
            if (r.Verified && string.IsNullOrWhiteSpace(r.Qualification)) throw Error("Опишіть перевірену кваліфікацію або документ.");
            if(r.Verified && !t.Verified && !await db.TeacherDocuments.AnyAsync(d=>d.TeacherId==t.Id && d.Status=="Accepted",ct))throw Error("Спочатку перевірте й підтвердьте документ кваліфікації в розділі Правила й перевірки.");
            t.Verified = r.Verified; t.Active = r.Active; t.Qualification = r.Qualification?.Trim() ?? "";
            if (t.Qualification.Length > 3000) throw Error("Опис кваліфікації до 3000 символів.");
            if (t.UserId is Guid uid) { var u = await db.Accounts.SingleAsync(x => x.Id == uid, ct); u.IsActive = r.Active; if (!r.Active) await db.AuthSessions.Where(x => x.UserId == uid).ExecuteUpdateAsync(s => s.SetProperty(x => x.Revoked, true), ct); }
            rules.Audit(User(c), "teacher.verify", id); await db.SaveChangesAsync(ct); return Results.NoContent();
        });
        admin.MapPut("/groups/{id:guid}/teacher", async (Guid id, AssignTeacherCommand r, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(610051)", ct);
            if (!await db.Teachers.AnyAsync(x => x.Id == r.TeacherId && x.Verified && x.Active && (x.UserId == null || db.Accounts.Any(u => u.Id == x.UserId && u.IsActive && u.Role == "Teacher")), ct)) throw Error("Оберіть активний підтверджений профіль викладача.");
            var g = await db.Groups.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("Групу не знайдено.");
            if (g.Archived || await db.Lessons.AnyAsync(x => x.GroupId == id && x.Status == "Scheduled", ct)) throw Error("Спочатку завершіть або скасуйте заплановані заняття групи.");
            g.TeacherId = r.TeacherId; rules.Audit(User(c), "group.teacher", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return Results.NoContent();
        });
        admin.MapPost("/groups/{id:guid}/archive", async (Guid id, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(610051)", ct);
            var snapshot=await db.Groups.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct) ?? throw Error("Групу не знайдено.");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.courses WHERE id={snapshot.CourseId} FOR UPDATE",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.cohort_groups WHERE id={id} FOR UPDATE",ct);
            var g = await db.Groups.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("Групу не знайдено.");
            if (await db.Lessons.AnyAsync(x => x.GroupId == id && x.Status == "Scheduled", ct)) throw Error("Спочатку завершіть або скасуйте майбутні заняття.");
            g.Archived = true; rules.Audit(User(c), "group.archive", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return Results.NoContent();
        });
        admin.MapPost("/courses", async (CourseCommand r, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) => await SaveCourse(null, r, User(c), db, rules, ct));
        admin.MapPut("/courses/{id:guid}", async (Guid id, CourseCommand r, HttpContext c, MathHubDbContext db, IntegrationService rules, CancellationToken ct) => await SaveCourse(id, r, User(c), db, rules, ct));
        admin.MapGet("/audit", async (MathHubDbContext db, CancellationToken ct) => await db.Audit.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync(ct));
    }
    static async Task<CourseRow> SaveCourse(Guid? id, CourseCommand r, Guid actor, MathHubDbContext db, IntegrationService rules, CancellationToken ct)
    {
        return await new MathHub.Infrastructure.Groups.CourseCatalogService(db,rules).Save(actor,id,new(r.Title,r.Description,r.Context,r.PricePerLesson,r.Slots,r.Active,r.TeacherId,r.Format,r.StudyMode,r.WeeklyLessons,r.Purpose,r.MinAge,r.MaxAge,r.ComparisonPrice,r.Location),ct);
    }
}
