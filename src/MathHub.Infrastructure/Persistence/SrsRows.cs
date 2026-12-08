namespace MathHub.Infrastructure.Persistence;

public sealed class SchoolSettingsRow
{
    public int Id { get; set; } = 1;
    public int Version { get; set; } = 1;
    public int RetakeDays { get; set; } = 30;
    public int ReservationMinutes { get; set; } = 15;
}
public sealed class LearningModuleRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string Status { get; set; } = "Open";
    public DateTimeOffset? ClosedAt { get; set; }
}
public sealed class ModuleParticipantRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ModuleId { get; set; }
    public Guid StudentId { get; set; }
    public int InitialScore { get; set; }
}
public sealed class CertificateRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TestId { get; set; }
    public Guid StudentId { get; set; }
    public string Code { get; set; } = Guid.NewGuid().ToString("N").ToUpperInvariant();
    public string StudentName { get; set; } = "";
    public string ModuleTitle { get; set; } = "";
    public int InitialScore { get; set; }
    public int FinalScore { get; set; }
    public string Rank { get; set; } = "";
    public DateTimeOffset IssuedAt { get; set; }
}
public sealed class TeacherReviewRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TeacherId { get; set; }
    public Guid StudentId { get; set; }
    public Guid AuthorId { get; set; }
    public int Rating { get; set; }
    public string Text { get; set; } = "";
    public bool Hidden { get; set; }
    public string ModerationReason { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class LeagueProfileRow
{
    public Guid StudentId { get; set; }
    public string Alias { get; set; } = "";
    public bool OptIn { get; set; }
    public bool ParentConsent { get; set; }
    public Guid ChangedBy { get; set; }
}
public sealed class TeacherDocumentRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TeacherId { get; set; }
    public Guid UploadId { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public string Status { get; set; } = "Pending";
    public string Decision { get; set; } = "";
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}
