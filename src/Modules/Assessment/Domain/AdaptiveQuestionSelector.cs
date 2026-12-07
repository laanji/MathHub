using MathHub.SharedKernel.Domain;

namespace MathHub.Modules.Assessment.Domain;

public sealed record AdaptiveCandidate(Guid Id, string Topic, double Difficulty);
public sealed record SeenQuestion(Guid Id, string Topic);

public static class AdaptiveQuestionSelector
{
    public const double Window = 5;

    public static AdaptiveCandidate? Select(IEnumerable<AdaptiveCandidate> bank, double theta,
        IReadOnlyCollection<SeenQuestion> history, IReadOnlyCollection<string> keyTopics)
    {
        if (!double.IsFinite(theta) || theta is < 0 or > 100)
            throw new BusinessRuleException("assessment.theta", "Некоректний рівень знань.");
        var seen = history.Select(x => x.Id).ToHashSet();
        var counts = history.GroupBy(x => x.Topic).ToDictionary(g => g.Key, g => g.Count());
        var required = keyTopics.ToHashSet(StringComparer.Ordinal);
        return bank.Where(q => !seen.Contains(q.Id) && double.IsFinite(q.Difficulty)
                && q.Difficulty is >= 0 and <= 100 && Math.Abs(q.Difficulty - theta) <= Window)
            .OrderBy(q => required.Contains(q.Topic) ? 0 : 1)
            .ThenBy(q => counts.GetValueOrDefault(q.Topic))
            .ThenBy(q => Math.Abs(q.Difficulty - theta))
            .ThenBy(q => q.Id)
            .FirstOrDefault();
    }

    public static bool CoversKeyTopics(IEnumerable<string> topics, IEnumerable<string> required)
        => required.All(topics.ToHashSet(StringComparer.Ordinal).Contains);
}
