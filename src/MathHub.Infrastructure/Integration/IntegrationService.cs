using MathHub.Infrastructure.Persistence;
using MathHub.Infrastructure.Security;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;

namespace MathHub.Infrastructure.Integration;

// Shared access checks and transactional helpers for integrated application services.
public sealed class IntegrationService(MathHubDbContext db, IClock clock)
{
    public DateTimeOffset Now => clock.UtcNow;
    public static DateOnly KyivDay(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, "Europe/Kyiv").DateTime);
    public static RequestRejectedException Error(string message, ErrorKind kind = ErrorKind.Validation) => new(kind, "integration.rule", message);
    public static string Text(string? value, int max, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max || value.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))) throw Error($"{label}: від 1 до {max} символів.");
        return value.Trim();
    }
    public static string Url(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        if (value.Length > 2000 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.IsNullOrEmpty(uri.UserInfo)) throw Error("Посилання має починатися з https://.");
        return value.Trim();
    }
    public async Task<AccountRow> LockUser(Guid id, CancellationToken ct) => await db.Accounts.FromSqlInterpolated($"SELECT * FROM identity.users WHERE id={id} FOR UPDATE").SingleAsync(ct);
    public async Task<AccountRow> Student(Guid actor, Guid student, bool payment, CancellationToken ct)
    {
        var user = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == student && x.Role == "Student", ct) ?? throw Error("Учня не знайдено.", ErrorKind.NotFound);
        if (actor != student && !await db.ParentLinks.AnyAsync(x => x.ParentId == actor && x.ChildId == student && x.ConfirmedAt != null, ct)) throw Error("Немає доступу до даних учня.", ErrorKind.Forbidden);
        if (payment && actor == student && IdentityService.Age(user.BirthDate, Now) < 16) throw Error("Оплату учня до 16 років виконує хтось із батьків.", ErrorKind.Forbidden);
        return user;
    }
    public async Task<TeacherRow> Teacher(Guid actor, CancellationToken ct) => await db.Teachers.SingleOrDefaultAsync(x => x.UserId == actor && x.Active && x.Verified, ct) ?? throw Error("Потрібен активний підтверджений профіль викладача.", ErrorKind.Forbidden);
    public async Task<LessonRow> TeacherLesson(Guid actor, Guid id, CancellationToken ct)
    {
        var teacher = await Teacher(actor, ct);
        return await db.Lessons.SingleOrDefaultAsync(x => x.Id == id && x.TeacherId == teacher.Id, ct) ?? throw Error("Заняття вашої групи не знайдено.", ErrorKind.Forbidden);
    }
    public async Task<EnrollmentRow> Access(Guid student, Guid group, CancellationToken ct, DateTimeOffset? lessonAt = null)
    {
        var e = await db.Enrollments.Where(x=>x.StudentId==student && x.GroupId==group && (x.Status=="Active" || x.Status=="Left")).OrderByDescending(x=>x.CreatedAt).FirstOrDefaultAsync(ct) ?? throw Error("Потрібен запис на курс.",ErrorKind.Forbidden);
        if(e.Status!="Active" && !await db.Enrollments.AnyAsync(x=>x.StudentId==student && x.CourseId==e.CourseId && x.Status=="Active",ct))throw Error("Потрібен активний доступ до курсу.",ErrorKind.Forbidden);
        if(e.Status=="Left" && lessonAt.HasValue && (!e.LeftAt.HasValue || lessonAt.Value>e.LeftAt.Value))throw Error("Заняття відбулося після вашого переходу в іншу групу.",ErrorKind.Forbidden);
        var u = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == student, ct);
        if (u.LowBalanceSince <= Now.AddDays(-7) && u.Balance < e.PriceSnapshot) throw Error("Пільговий період завершено. Поповніть навчальний баланс.", ErrorKind.Forbidden);
        return e;
    }
    public void Audit(Guid actor, string action, Guid target) => db.Audit.Add(new AuditRow { ActorId = actor, Action = action, TargetId = target, CreatedAt = Now });
    public async Task Notify(Guid user, string key, string title, string body, CancellationToken ct)
    {
        var users = new List<Guid> { user };
        var account = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == user, ct);
        if (account.Role == "Student" && IdentityService.Age(account.BirthDate, Now) < 16)
            users.AddRange(await db.ParentLinks.Where(x => x.ChildId == user && x.ConfirmedAt != null && x.ParentId != null).Select(x => x.ParentId!.Value).ToListAsync(ct));
        foreach (var uid in users.Distinct())
            if (!db.Notices.Local.Any(x => x.UserId == uid && x.Key == key) && !await db.Notices.AnyAsync(x => x.UserId == uid && x.Key == key, ct))
                db.Notices.Add(new NoticeRow { UserId = uid, Key = key, Title = title, Body = body, CreatedAt = Now });
    }
    public async Task Activity(Guid student, string source, CancellationToken ct)
    {
        var day = KyivDay(Now);
        if (!await db.Activities.AnyAsync(x => x.StudentId == student && x.Day == day, ct)) db.Activities.Add(new ActivityRow { StudentId = student, Day = day, Source = source });
    }
    public async Task<int> Streak(Guid student, CancellationToken ct)
    {
        var days = await db.Activities.Where(x => x.StudentId == student).OrderByDescending(x => x.Day).Select(x => x.Day).ToListAsync(ct);
        return MathHub.Modules.Gamification.Domain.Streak.Calculate(student,days,KyivDay(Now)).CurrentDays;
    }
}
