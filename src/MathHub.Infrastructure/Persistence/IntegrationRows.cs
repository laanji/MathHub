namespace MathHub.Infrastructure.Persistence;

public sealed class LessonRow
{
    public string Format { get; set; } = "Group";
    public string StudyMode { get; set; } = "Online";
    public string Location { get; set; } = "";
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public Guid TeacherId { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public string MeetingUrl { get; set; } = "";
    public string RecordingUrl { get; set; } = "";
    public string Status { get; set; } = "Scheduled";
}
public sealed class AttendanceRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LessonId { get; set; }
    public Guid StudentId { get; set; }
    public bool Present { get; set; }
    public DateTimeOffset MarkedAt { get; set; }
}
public sealed class HomeworkRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LessonId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTimeOffset DueAt { get; set; }
    public string MaterialUrl { get; set; } = "";
}
public sealed class SubmissionRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HomeworkId { get; set; }
    public Guid StudentId { get; set; }
    public string Text { get; set; } = "";
    public Guid? FileId { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public string Status { get; set; } = "Submitted";
    public int? Grade { get; set; }
    public string Feedback { get; set; } = "";
}
public sealed class UploadRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public string Name { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class LedgerRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid ActorId { get; set; }
    public Guid RequestId { get; set; }
    public Guid? LessonId { get; set; }
    public string Kind { get; set; } = "TopUp";
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class NoticeRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool Read { get; set; }
    public bool EmailDelivered { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class ActivityRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public DateOnly Day { get; set; }
    public string Source { get; set; } = "";
}
public sealed class DailyAnswerRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public DateOnly Day { get; set; }
    public bool Correct { get; set; }
}
public sealed class SupportTicketRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Subject { get; set; } = "";
    public string Status { get; set; } = "Open";
    public string Priority { get; set; } = "Normal";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class TicketMessageRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Guid AuthorId { get; set; }
    public string Text { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class AuditRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorId { get; set; }
    public string Action { get; set; } = "";
    public Guid TargetId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class AccountTokenRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Purpose { get; set; } = "Reset";
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public bool Used { get; set; }
}
