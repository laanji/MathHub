using System.Globalization;
using MathHub.SharedKernel.Domain;

namespace MathHub.Modules.Assessment.Domain;

public static class QuestionAnswerRules
{
    public const string SingleChoice = "SingleChoice";
    public const string Numeric = "Numeric";
    public static string RankFor(double difficulty) => RankResolver.Resolve(MathScore.FromEstimate(difficulty)).Name;

    public static bool TryNumber(string? text, out decimal number)
    {
        number = 0;
        return text is { Length: > 0 and <= 64 }
            && decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out number) && number is >= -1_000_000_000_000m and <= 1_000_000_000_000m;
    }

    public static void Validate(string type, string expected, IReadOnlyList<string> options, decimal tolerance)
    {
        if (type == SingleChoice && options.Count == 4 && options.All(o => !string.IsNullOrWhiteSpace(o) && o == o.Trim() && o.Length <= 200)
            && options.Distinct(StringComparer.Ordinal).Count() == 4 && options.Contains(expected) && tolerance == 0) return;
        if (type == Numeric && options.Count == 0 && TryNumber(expected, out _) && tolerance is >= 0 and <= 1 && decimal.Round(tolerance,6) == tolerance) return;
        throw new BusinessRuleException("question.answer", "Оберіть тип відповіді: чотири різні варіанти без зайвих пробілів або число з похибкою 0–1 (до 6 знаків після коми).");
    }

    public static bool Evaluate(string type, string expected, string submitted, IReadOnlyList<string> options, decimal tolerance)
    {
        if (type == Numeric)
        {
            if (!TryNumber(submitted, out var actual) || !TryNumber(expected, out var answer))
                throw new BusinessRuleException("answer.numeric", "Введіть число; дробову частину можна відокремити комою або крапкою.");
            return Math.Abs(answer - actual) <= tolerance;
        }
        if (type != SingleChoice || !options.Contains(submitted.Trim()))
            throw new BusinessRuleException("answer.option", "Оберіть один із запропонованих варіантів.");
        return submitted.Trim() == expected;
    }
}
