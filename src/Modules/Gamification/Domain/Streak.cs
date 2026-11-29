namespace MathHub.Modules.Gamification.Domain;
public sealed record Streak(Guid StudentId, int CurrentDays, DateOnly? LastActiveDay)
{
    public static Streak Calculate(Guid studentId, IEnumerable<DateOnly> days, DateOnly today)
    {
        var ordered=days.Distinct().OrderByDescending(x=>x).ToArray();var expected=today;
        if(ordered.Length>0 && ordered[0]==today.AddDays(-1)) expected=today.AddDays(-1);
        var count=0;foreach(var day in ordered){if(day!=expected)break;count++;expected=expected.AddDays(-1);}
        return new(studentId,count,ordered.Length==0?null:ordered[0]);
    }
}
