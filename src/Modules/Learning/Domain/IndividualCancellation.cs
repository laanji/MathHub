namespace MathHub.Modules.Learning.Domain;
public static class IndividualCancellation
{
    public static bool IsFree(DateTimeOffset startsAt,DateTimeOffset now) => startsAt-now>=TimeSpan.FromHours(12);
}
