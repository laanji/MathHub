namespace MathHub.Modules.Assessment.Domain;

public static class AssessmentCurriculum
{
    private static readonly IReadOnlyDictionary<string, string[]> TopicsByContext = new Dictionary<string, string[]>
    {
        ["starter"] = ["Додавання", "Віднімання", "Множення", "Ділення", "Порядок дій"],
        ["elementary"] = ["Відсотки", "Звичайні дроби", "Десяткові дроби", "Пропорції", "Задачі на частини"],
        ["intermediate"] = ["Лінійні рівняння", "Вирази", "Лінійна функція", "Степені", "Системи рівнянь"],
        ["advanced"] = ["Квадратні рівняння", "Нерівності", "Квадратична функція", "Прогресії", "Координатна геометрія"],
        ["proficient"] = ["Похідна", "Тригонометрія", "Логарифми", "Ймовірність", "Стереометрія"],
        ["master"] = ["Визначники", "Комбінаторика", "Теорія чисел", "Параметри", "Нестандартні рівняння"]
    };
    public static IReadOnlyList<string> Topics(string context)
        => TopicsByContext.TryGetValue(context, out var topics) ? topics : [];
}
