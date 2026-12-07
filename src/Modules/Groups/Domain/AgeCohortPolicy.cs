using MathHub.SharedKernel.Domain;

namespace MathHub.Modules.Groups.Domain;

public sealed record AgeCohortDefinition(string Name, int MinAge, int MaxAge);
public static class AgeCohortPolicy
{
    public static readonly IReadOnlyList<AgeCohortDefinition> Defaults =
        [new("5–8", 5, 8), new("9–12", 9, 12), new("13–15", 13, 15), new("16–17", 16, 17), new("18+", 18, 100)];

    public static IReadOnlyList<AgeCohortDefinition> Validate(IEnumerable<AgeCohortDefinition> definitions)
    {
        var sorted = definitions.OrderBy(c => c.MinAge).ToArray();
        if (sorted.Length is < 1 or > 20 || sorted.Any(c => string.IsNullOrWhiteSpace(c.Name) || c.Name.Trim().Length > 40
            || c.Name.Any(char.IsControl) || c.MinAge < 5 || c.MaxAge > 100 || c.MinAge > c.MaxAge)
            || sorted.Select(c => c.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != sorted.Length
            || sorted[0].MinAge != 5 || sorted[^1].MaxAge != 100
            || sorted.Zip(sorted.Skip(1)).Any(pair => pair.First.MaxAge + 1 != pair.Second.MinAge))
            throw new BusinessRuleException("cohorts.invalid", "Когорти повинні мати різні назви та без прогалин і перетинів охоплювати вік від 5 до 100 років.");
        return sorted.Select(c => c with { Name = c.Name.Trim() }).ToArray();
    }

    public static AgeCohortDefinition Resolve(IEnumerable<AgeCohortDefinition> definitions, int age)
        => Validate(definitions).SingleOrDefault(c => age >= c.MinAge && age <= c.MaxAge)
            ?? throw new BusinessRuleException("cohorts.age", "Вік учня поза допустимими межами.");
}
