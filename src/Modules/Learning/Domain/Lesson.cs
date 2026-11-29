using MathHub.SharedKernel.Domain;
namespace MathHub.Modules.Learning.Domain;
public sealed record Lesson(Guid Id, Guid GroupId, Guid TeacherId, DateTimeOffset StartsAt, TimeSpan Duration)
{
    public static void ValidateSchedule(DateTimeOffset start, int minutes, DateTimeOffset now)
    {
        if(minutes is < 15 or > 180 || start<now.AddMinutes(-5) || start>now.AddYears(1))
            throw new BusinessRuleException("lesson.schedule", "Дата заняття має бути актуальною, тривалість — 15–180 хвилин.");
    }
}
