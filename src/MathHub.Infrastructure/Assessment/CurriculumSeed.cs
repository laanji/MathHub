using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Assessment.Domain;
using Microsoft.EntityFrameworkCore;

namespace MathHub.Infrastructure.Assessment;

public static class CurriculumSeed
{
    public static async Task EnsureAsync(MathHubDbContext db, CancellationToken ct)
    {
        var ids = (await db.Questions.Select(q => q.Id).ToListAsync(ct)).ToHashSet();
        foreach (var context in SeedData.Contexts.Select(c => c.Id))
            for (var topic = 0; topic < AssessmentCurriculum.Topics(context).Count; topic++)
                for (var b = 0; b <= 100; b++)
                {
                    var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"MathHub.Curriculum.v2:{context}:{topic}:{b}"))[..16]);
                    if (ids.Contains(id)) continue;
                    var n = b + 2; var k = b % 7 + 2;
                    var (text, answer, explanation) = Build(context, topic, n, k);
                    var numeric = b % 4 == 0;
                    string Format(decimal value) => value.ToString("0.######", CultureInfo.InvariantCulture);
                    var expected = Format(answer);
                    db.Questions.Add(new QuestionRow {
                        Id = id, Context = context, Topic = AssessmentCurriculum.Topics(context)[topic], Text = text,
                        Difficulty = b, Rank = QuestionAnswerRules.RankFor(b), AnswerType = numeric ? "Numeric" : "SingleChoice",
                        CorrectAnswer = expected, OptionsJson = numeric ? "[]" : JsonSerializer.Serialize(new[] { answer, answer + 1, answer - 2, answer + 3 }.Select(Format)),
                        Explanation = explanation, Active = true
                    });
                }
        foreach (var question in await db.Questions.Where(q => q.Rank == "").ToListAsync(ct))
            question.Rank = QuestionAnswerRules.RankFor(question.Difficulty);
    }

    private static (string Text, decimal Answer, string Explanation) Build(string context, int topic, int n, int k)
        => (context, topic) switch
        {
            ("starter", 0) => ($"Обчисліть {n} + {k}.", n + k, $"Додаємо {k} до {n}: {n+k}."),
            ("starter", 1) => ($"Обчисліть {3*n} − {k}.", 3*n-k, $"Від {3*n} віднімаємо {k}: {3*n-k}."),
            ("starter", 2) => ($"Обчисліть {n} × {k}.", n*k, $"Добуток дорівнює {n*k}."),
            ("starter", 3) => ($"Обчисліть {n*k} ÷ {k}.", n, $"Оскільки {n} × {k} = {n*k}, частка дорівнює {n}."),
            ("starter", _) => ($"Обчисліть {n} + {k} × 2.", n+2*k, $"Спочатку множення: {k} × 2 = {2*k}; потім додавання: {n+2*k}."),
            ("elementary", 0) => ($"Знайдіть {k*5}% від {n*20}.", n*k, $"{n*20} × {k*5}/100 = {n*k}."),
            ("elementary", 1) => ($"Обчисліть {n}/4 + 2/4. Відповідь запишіть десятковим дробом.", (n+2)/4m, "За однакових знаменників додаємо чисельники та ділимо суму на 4."),
            ("elementary", 2) => ($"Обчисліть {n}/10 + {k}/100. Запишіть десятковий дріб.", n/10m+k/100m, $"Спільний знаменник 100: ({10*n}+{k})/100."),
            ("elementary", 3) => ($"Знайдіть x із пропорції x/{n} = {k}/2.", n*k/2m, $"За основною властивістю пропорції 2x = {n*k}."),
            ("elementary", _) => ($"{n*k} предметів поділили порівну між {k} учнями. Скільки отримав кожен?", n, $"{n*k} ÷ {k} = {n}."),
            ("intermediate", 0) => ($"Розв’яжіть рівняння 2x + {k} = {2*n+k}.", n, $"Віднімаємо {k} і ділимо на 2: x = {n}."),
            ("intermediate", 1) => ($"Обчисліть 2a + 3b − a, якщо a={n}, b={k}.", n+3*k, "Зводимо подібні доданки: a + 3b; підставляємо значення."),
            ("intermediate", 2) => ($"Знайдіть f(2), якщо f(x)={k}x+{n}.", 2*k+n, "Підставляємо x=2 у формулу функції."),
            ("intermediate", 3) => ($"Обчисліть {n}².", n*n, $"Квадрат числа — добуток {n} × {n}."),
            ("intermediate", _) => ($"Знайдіть x у системі x+y={n+k}, x−y={n-k}.", n, $"Додаємо рівняння: 2x={2*n}, тому x={n}."),
            ("advanced", 0) => ($"Знайдіть додатний корінь рівняння x²={n*n}.", n, "Додатний корінь — квадратний корінь правої частини."),
            ("advanced", 1) => ($"Яке найбільше ціле x задовольняє 3x+{k}<{3*n+k}?", n-1, $"Після перетворення x<{n}; найбільше ціле — {n-1}."),
            ("advanced", 2) => ($"Знайдіть найменше значення f(x)=(x−{n})²+{k}.", k, $"Квадрат невід’ємний; при x={n} він дорівнює нулю, мінімум — {k}."),
            ("advanced", 3) => ($"В арифметичній прогресії a₁={n}, d={k}. Знайдіть a₅.", n+4*k, "Використовуємо a₅=a₁+4d."),
            ("advanced", _) => ($"Знайдіть відстань між точками ({n}; {k}) та ({n+3}; {k+4}).", 5, "За формулою відстані √(3²+4²)=5."),
            ("proficient", 0) => ($"Знайдіть f′(2), якщо f(x)=x³+{n}x.", 12+n, $"f′(x)=3x²+{n}; підставляємо x=2."),
            ("proficient", 1) => ($"Обчисліть sin(π/2)+{n}cos(0).", n+1, "sin(π/2)=1, cos(0)=1."),
            ("proficient", 2) => ($"Обчисліть log₂({1<<k}).", k, $"Оскільки 2^{k}={1<<k}, логарифм дорівнює {k}."),
            ("proficient", 3) => ($"У коробці 100 кульок, із них {n-2} червоних. Яка ймовірність витягнути червону? Запишіть десятковий дріб.", (n-2)/100m, "Ймовірність — кількість сприятливих результатів, поділена на 100."),
            ("proficient", _) => ($"Знайдіть об’єм прямокутного паралелепіпеда зі сторонами {n}, {k} та 3.", 3*n*k, "Об’єм дорівнює добутку трьох вимірів."),
            ("master", 0) => ($"Обчисліть визначник матриці з рядками ({n}; {k}) та (2; 3).", 3*n-2*k, "Визначник 2×2: ad−bc."),
            ("master", 1) => ($"Скількома способами можна обрати двох учнів із {n+2}?", (n+2)*(n+1)/2m, "Кількість комбінацій C(m,2)=m(m−1)/2."),
            ("master", 2) => ($"Знайдіть НСД чисел {6*n} і {9*n}.", 3*n, $"НСД(6n,9n)=3n; тут n={n}."),
            ("master", 3) => ($"За якого a рівняння x²−{2*n}x+a=0 має один подвійний корінь?", n*n, "Подвійний корінь існує при D=0, тобто a=n²."),
            _ => ($"Розв’яжіть рівняння √(x+{n})={k}.", k*k-n, $"Підносимо до квадрата: x+{n}={k*k}. Отриманий корінь задовольняє область визначення.")
        };
}
