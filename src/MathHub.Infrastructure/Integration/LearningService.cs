using MathHub.Infrastructure.Persistence;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Infrastructure.Integration;
public sealed record LessonCommand(Guid GroupId, string Title, DateTimeOffset StartsAt, int DurationMinutes, string MeetingUrl);
public sealed record HomeworkCommand(string Title, string Description, DateTimeOffset DueAt, string? MaterialUrl);
public sealed record SubmitHomework(string Text, Guid? FileId);
public sealed record GradeCommand(int Grade, string? Feedback);
public sealed class LearningService(MathHubDbContext db, IntegrationService rules)
{
    public async Task<object> StudentOverview(Guid actor, Guid student, CancellationToken ct)
    {
        var u = await rules.Student(actor, student, false, ct);
        var memberships=await db.Enrollments.AsNoTracking().Where(x=>x.StudentId==student && (x.Status=="Active" || x.Status=="Left")).ToListAsync(ct);
        var groups=memberships.Select(e=>e.GroupId).Distinct().ToList();
        var lessons = await db.Lessons.AsNoTracking().Where(x => groups.Contains(x.GroupId)).OrderBy(x => x.StartsAt).ToListAsync(ct);
        lessons=lessons.Where(l=>memberships.Any(e=>e.GroupId==l.GroupId && (e.Status=="Active" || e.LeftAt.HasValue && l.StartsAt<=e.LeftAt.Value))).ToList();
        var allowedGroups = new HashSet<Guid>();
        foreach (var group in groups) { try { await rules.Access(student, group, ct); allowedGroups.Add(group); } catch (RequestRejectedException) { } }
        var ids = lessons.Where(x => allowedGroups.Contains(x.GroupId)).Select(x => x.Id).ToList();
        foreach (var l in lessons.Where(x => !allowedGroups.Contains(x.GroupId))) { l.MeetingUrl = ""; l.RecordingUrl = ""; }
        return new { student = new { u.Id, u.DisplayName, u.MathScore, u.Balance, u.LowBalanceSince, u.ExtendedGroupConsent, u.WaitingSince }, lessons,
            homework = await db.Homeworks.AsNoTracking().Where(x => ids.Contains(x.LessonId)).OrderBy(x => x.DueAt).ToListAsync(ct),
            submissions = await db.Submissions.AsNoTracking().Where(x => x.StudentId == student).OrderByDescending(x => x.SubmittedAt).ToListAsync(ct),
            attendance = await db.Attendances.AsNoTracking().Where(x => x.StudentId == student).ToListAsync(ct), streak = await rules.Streak(student, ct) };
    }
    public async Task<object> TeacherOverview(Guid actor, CancellationToken ct)
    {
        var t = await rules.Teacher(actor, ct);
        var groups = await db.Groups.AsNoTracking().Where(x => x.TeacherId == t.Id).ToListAsync(ct);
        var ids = groups.Select(x => x.Id).ToList();
        var lessons = await db.Lessons.AsNoTracking().Where(x => x.TeacherId == t.Id).OrderBy(x => x.StartsAt).ToListAsync(ct);
        var lessonIds = lessons.Select(x => x.Id).ToList();
        var homework = await db.Homeworks.AsNoTracking().Where(x => lessonIds.Contains(x.LessonId)).ToListAsync(ct);
        var hwIds = homework.Select(x => x.Id).ToList();
        return new { groups, lessons, homework,
            members = await (from e in db.Enrollments join u in db.Accounts on e.StudentId equals u.Id where ids.Contains(e.GroupId) && e.Status == "Active" select new { e.GroupId, studentId = u.Id, u.DisplayName, u.MathScore }).ToListAsync(ct),
            submissions = await db.Submissions.AsNoTracking().Where(x => hwIds.Contains(x.HomeworkId)).OrderByDescending(x => x.SubmittedAt).ToListAsync(ct),
            attendance = await db.Attendances.AsNoTracking().Where(x => lessonIds.Contains(x.LessonId)).ToListAsync(ct) };
    }
    public async Task<LessonRow> SaveLesson(Guid actor, Guid? id, LessonCommand r, CancellationToken ct)
    {
        var t = await rules.Teacher(actor, ct);
        var title = Text(r.Title, 150, "Назва заняття"); var url = Url(r.MeetingUrl);
        if (r.DurationMinutes is < 15 or > 180 || r.StartsAt < rules.Now.AddMinutes(-5) || r.StartsAt > rules.Now.AddYears(1)) throw Error("Вкажіть майбутню дату, тривалість 15–180 хв і посилання на конференцію.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(610051)", ct);
        var g = await db.Groups.SingleOrDefaultAsync(x => x.Id == r.GroupId && x.TeacherId == t.Id && !x.Archived, ct) ?? throw Error("Групу не призначено вам або її архівовано.", ErrorKind.Forbidden);
        var course=await db.Courses.SingleAsync(c=>c.Id==g.CourseId,ct);
        if (await db.Enrollments.CountAsync(x => x.GroupId == g.Id && x.Status == "Active", ct) < (course.Format=="Individual"?1:3)) throw Error("Заняття мінігрупи доступні після підтвердження щонайменше 3 учнів.");
        if(course.StudyMode=="Online" && url.Length==0)throw Error("Для дистанційного заняття потрібне HTTPS-посилання.");
        MathHub.Modules.Learning.Domain.Lesson.ValidateSchedule(r.StartsAt,r.DurationMinutes,rules.Now);
        var end = r.StartsAt.AddMinutes(r.DurationMinutes);
        if (await db.Lessons.AnyAsync(x => x.Id != id && x.Status == "Scheduled" && (x.TeacherId == t.Id || x.GroupId == g.Id) && x.StartsAt < end && x.StartsAt.AddMinutes(x.DurationMinutes) > r.StartsAt, ct)) throw Error("Цей час перетинається з іншим заняттям викладача або групи.", ErrorKind.Conflict);
        var lesson = id.HasValue ? await rules.TeacherLesson(actor, id.Value, ct) : new LessonRow { GroupId = g.Id, TeacherId = t.Id };
        if (lesson.Status != "Scheduled" || lesson.GroupId != g.Id) throw Error("Змінювати можна лише заплановане заняття тієї самої групи.");
        lesson.Title = title; lesson.StartsAt = r.StartsAt.ToUniversalTime(); lesson.DurationMinutes = r.DurationMinutes; lesson.MeetingUrl = url;lesson.Format=course.Format;lesson.StudyMode=course.StudyMode;lesson.Location=course.Location;
        if (!id.HasValue) db.Lessons.Add(lesson);
        foreach (var student in await db.Enrollments.Where(x => x.GroupId == g.Id && x.Status == "Active").Select(x => x.StudentId).ToListAsync(ct))
            await rules.Notify(student, $"schedule:{lesson.Id}:{rules.Now.Ticks}", id.HasValue ? "Розклад змінено" : "Нове заняття", title + " · " + lesson.StartsAt.ToString("u"), ct);
        rules.Audit(actor, id.HasValue ? "lesson.update" : "lesson.create", lesson.Id);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return lesson;
    }
    public async Task MarkAttendance(Guid actor, Guid lessonId, Guid student, bool present, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await rules.LockUser(student, ct);
        var lesson = await rules.TeacherLesson(actor, lessonId, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM learning.lessons WHERE id={lessonId} FOR UPDATE", ct);
        await db.Entry(lesson).ReloadAsync(ct);
        if (lesson.Status == "Cancelled" || lesson.StartsAt > rules.Now) throw Error("Відвідуваність відмічається після початку чинного заняття.");
        var enrollment = await db.Enrollments.SingleOrDefaultAsync(x => x.GroupId == lesson.GroupId && x.StudentId == student && x.Status == "Active", ct) ?? throw Error("Учень не входить до групи.");
        var row = await db.Attendances.SingleOrDefaultAsync(x => x.LessonId == lessonId && x.StudentId == student, ct);
        if (row is not null) { if (row.Present == present) return; throw Error("Відвідуваність уже зафіксована. Зверніться до підтримки для виправлення."); }
        db.Attendances.Add(new AttendanceRow { LessonId = lessonId, StudentId = student, Present = present, MarkedAt = rules.Now });
        if (present)
        {
            user.Balance -= enrollment.PriceSnapshot;
            db.Ledger.Add(new LedgerRow { StudentId = student, ActorId = actor, LessonId = lessonId, RequestId = Guid.NewGuid(), Kind = "Lesson", Amount = -enrollment.PriceSnapshot, Description = lesson.Title, CreatedAt = rules.Now });
            await rules.Activity(student, "Attendance", ct);
            if (user.Balance < enrollment.PriceSnapshot) { user.LowBalanceSince ??= rules.Now; await rules.Notify(student, $"balance:{lessonId}", "Час поповнити баланс", "До блокування доступу діє пільговий період 7 діб.", ct); }
        }
        lesson.Status = "Completed";
        rules.Audit(actor, "attendance.mark", lessonId); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task CancelLesson(Guid actor, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lesson = await rules.TeacherLesson(actor, id, ct);
        // Same user -> lesson lock order as attendance avoids circular waits.
        var students = await db.Enrollments.Where(x => x.GroupId == lesson.GroupId && x.Status == "Active").OrderBy(x => x.StudentId).Select(x => x.StudentId).ToListAsync(ct);
        foreach (var student in students) await rules.LockUser(student, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM learning.lessons WHERE id={id} FOR UPDATE", ct); await db.Entry(lesson).ReloadAsync(ct);
        if (lesson.Status == "Cancelled") return;
        lesson.Status = "Cancelled";
        foreach (var charge in await db.Ledger.Where(x => x.LessonId == id && x.Kind == "Lesson").ToListAsync(ct))
        {
            var u = await db.Accounts.SingleAsync(x => x.Id == charge.StudentId, ct); u.Balance -= charge.Amount;
            if (u.Balance >= 0) u.LowBalanceSince = null;
            db.Ledger.Add(new LedgerRow { StudentId = charge.StudentId, ActorId = actor, RequestId = Guid.NewGuid(), LessonId = id, Kind = "Refund", Amount = -charge.Amount, Description = "Скасування: " + lesson.Title, CreatedAt = rules.Now });
        }
        foreach (var student in students) await rules.Notify(student, $"cancel:{id}", "Заняття скасовано", lesson.Title + ". Списану вартість повернено на навчальний баланс.", ct);
        rules.Audit(actor, "lesson.cancel", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task<HomeworkRow> CreateHomework(Guid actor, Guid lessonId, HomeworkCommand r, CancellationToken ct)
    {
        var lesson = await rules.TeacherLesson(actor, lessonId, ct);
        if (lesson.Status == "Cancelled" || r.DueAt <= rules.Now || r.DueAt > rules.Now.AddYears(1)) throw Error("Потрібні чинне заняття та майбутній термін здачі.");
        var hw = new HomeworkRow { LessonId = lessonId, Title = Text(r.Title, 150, "Назва"), Description = Text(r.Description, 6000, "Опис"), DueAt = r.DueAt.ToUniversalTime(), MaterialUrl = Url(r.MaterialUrl) };
        db.Homeworks.Add(hw);
        foreach (var student in await db.Enrollments.Where(x => x.GroupId == lesson.GroupId && x.Status == "Active").Select(x => x.StudentId).ToListAsync(ct)) await rules.Notify(student, $"homework:{hw.Id}", "Нове домашнє завдання", hw.Title, ct);
        rules.Audit(actor, "homework.create", hw.Id); await db.SaveChangesAsync(ct); return hw;
    }
    public async Task<SubmissionRow> Submit(Guid actor, Guid id, SubmitHomework r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); await rules.LockUser(actor, ct);
        var hw = await db.Homeworks.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("Завдання не знайдено.", ErrorKind.NotFound);
        var lesson = await db.Lessons.SingleAsync(x => x.Id == hw.LessonId, ct); await rules.Access(actor, lesson.GroupId, ct,lesson.StartsAt);
        if (r.FileId.HasValue && !await db.Uploads.AnyAsync(x => x.Id == r.FileId && x.OwnerId == actor, ct)) throw Error("Файл не належить вашому акаунту.", ErrorKind.Forbidden);
        var answer = new SubmissionRow { HomeworkId = id, StudentId = actor, Text = Text(r.Text, 10000, "Відповідь"), FileId = r.FileId, SubmittedAt = rules.Now, Status = rules.Now <= hw.DueAt ? "Submitted" : "Late" };
        db.Submissions.Add(answer); await rules.Activity(actor, "Homework", ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return answer;
    }
    public async Task Grade(Guid actor, Guid id, GradeCommand r, CancellationToken ct)
    {
        if (r.Grade is < 1 or > 100 || (r.Feedback?.Length ?? 0) > 3000) throw Error("Оцінка від 1 до 100, коментар до 3000 символів.");
        var submission = await db.Submissions.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("Роботу не знайдено.", ErrorKind.NotFound);
        var hw = await db.Homeworks.SingleAsync(x => x.Id == submission.HomeworkId, ct); await rules.TeacherLesson(actor, hw.LessonId, ct);
        submission.Grade = r.Grade; submission.Feedback = r.Feedback?.Trim() ?? ""; submission.Status = "Graded";
        await rules.Notify(submission.StudentId, $"grade:{id}:{rules.Now.Ticks}", "Домашнє завдання перевірено", $"{hw.Title}: {r.Grade}/100. {submission.Feedback}", ct);
        rules.Audit(actor, "homework.grade", id); await db.SaveChangesAsync(ct);
    }
}
