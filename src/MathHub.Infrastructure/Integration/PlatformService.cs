using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Billing.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Infrastructure.Integration;
public sealed class PlatformService(MathHubDbContext db, IntegrationService rules, IPaymentGateway gateway)
{
    public async Task<object> Wallet(Guid actor, Guid student, CancellationToken ct)
    {
        var u = await rules.Student(actor, student, false, ct);
        return new { u.Balance, u.LowBalanceSince, transactions = await db.Ledger.AsNoTracking().Where(x => x.StudentId == student).OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync(ct) };
    }
    public async Task TopUp(Guid actor, Guid student, decimal amount, Guid requestId, string scenario, CancellationToken ct)
    {
        await rules.Student(actor, student, true, ct);
        if (amount is < 1 or > 100000 || decimal.Round(amount, 2) != amount || requestId == Guid.Empty || scenario is not ("success" or "declined")) throw Error("Сума 1–100000 грн із точністю до копійки та коректний сценарій оплати обов’язкові.");
        await using var tx = await db.Database.BeginTransactionAsync(ct); var u = await rules.LockUser(student, ct);
        var previous = await db.Ledger.SingleOrDefaultAsync(x => x.StudentId == student && x.RequestId == requestId, ct);
        if (previous != null) { if (previous.Amount != amount || previous.ActorId != actor || previous.Kind != "TopUp") throw Error("Ключ уже використано з іншими даними."); return; }
        if (scenario == "declined") throw Error("Тестовий платіж відхилено. Баланс не змінено.");
        var payment = await gateway.ChargeAsync(requestId, amount, ct); if (!payment.Succeeded) throw Error("Платіж відхилено.");
        u.Balance += amount;
        var required = await db.Enrollments.Where(x => x.StudentId == student && x.Status == "Active").Select(x => (decimal?)x.PriceSnapshot).MaxAsync(ct) ?? 0;
        if (u.Balance >= required) u.LowBalanceSince = null;
        db.Ledger.Add(new LedgerRow { StudentId = student, ActorId = actor, RequestId = requestId, Amount = amount, Kind = "TopUp", Description = "Тестове поповнення балансу", CreatedAt = rules.Now });
        await rules.Notify(student, $"topup:{requestId}", "Баланс поповнено", $"На навчальний баланс зараховано {amount:0.00} грн. Платіж тестовий.", ct);
        rules.Audit(actor, "wallet.topup", student); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task<object> Progress(Guid actor, Guid student, CancellationToken ct)
    {
        await rules.Student(actor, student, false, ct);
        var tests = await db.Tests.AsNoTracking().Where(x => x.StudentId == student && x.Status == "Completed").OrderByDescending(x => x.CompletedAt).Select(x => new { x.Id, x.Context, x.Score, x.CompletedAt }).ToListAsync(ct);
        var last = tests.FirstOrDefault();
        var answers = last == null ? [] : await (from a in db.Answers join q in db.Questions on a.QuestionId equals q.Id where a.TestId == last.Id select new { q.Topic, a.Correct }).ToListAsync(ct);
        return new { history = tests, topics = answers.GroupBy(x => x.Topic).Select(x => new { topic = x.Key, correct = x.Count(a => a.Correct), total = x.Count(), mastered = x.Count(a => a.Correct) * 100 / x.Count() >= 70 }), streak = await rules.Streak(student, ct) };
    }
    public async Task<object> Daily(Guid student, CancellationToken ct)
    {
        var day = KyivDay(rules.Now); var a = day.DayNumber % 13 + 4; var b = day.DayNumber % 7 + 2;
        var done = await db.DailyAnswers.SingleOrDefaultAsync(x => x.StudentId == student && x.Day == day, ct);
        return new { day, question = $"Обчисліть: {a} × {b} − {b}.", options = new[] { a * b - b + 2, a * b - b, a * b, a * b + b }, completed = done != null, correct = done?.Correct, streak = await rules.Streak(student, ct) };
    }
    public async Task<object> AnswerDaily(Guid student, int answer, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); await rules.LockUser(student, ct);
        var day = KyivDay(rules.Now); var a = day.DayNumber % 13 + 4; var b = day.DayNumber % 7 + 2;
        if (!await db.DailyAnswers.AnyAsync(x => x.StudentId == student && x.Day == day, ct))
        {
            if (!new[] { a * b - b + 2, a * b - b, a * b, a * b + b }.Contains(answer)) throw Error("Оберіть запропоновану відповідь.");
            db.DailyAnswers.Add(new DailyAnswerRow { StudentId = student, Day = day, Correct = answer == a * b - b });
            await rules.Activity(student, "Daily", ct); await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct); return await Daily(student, ct);
    }
    public async Task<object> Tickets(Guid actor, bool staff, CancellationToken ct)
    {
        var tickets = await db.Tickets.AsNoTracking().Where(x => staff || x.UserId == actor).OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct);
        var ids = tickets.Select(x => x.Id).ToList();
        return new { tickets, messages = await db.TicketMessages.AsNoTracking().Where(x => ids.Contains(x.TicketId)).OrderBy(x => x.CreatedAt).ToListAsync(ct) };
    }
    public async Task<SupportTicketRow> OpenTicket(Guid actor, string subject, string text, CancellationToken ct)
    {
        var row = new SupportTicketRow { UserId = actor, Subject = Text(subject, 150, "Тема звернення"), CreatedAt = rules.Now };
        db.Tickets.Add(row); db.TicketMessages.Add(new TicketMessageRow { TicketId = row.Id, AuthorId = actor, Text = Text(text, 5000, "Повідомлення"), CreatedAt = rules.Now });
        await db.SaveChangesAsync(ct); return row;
    }
    public async Task Reply(Guid actor, bool staff, Guid id, string text, string? status, string? priority, CancellationToken ct)
    {
        var ticket = await db.Tickets.SingleOrDefaultAsync(x => x.Id == id && (staff || x.UserId == actor), ct) ?? throw Error("Звернення не знайдено.", MathHub.SharedKernel.Application.ErrorKind.Forbidden);
        if (staff)
        {
            if (status is not ("Open" or "InProgress" or "Closed") || priority is not ("Low" or "Normal" or "High")) throw Error("Некоректний статус або пріоритет.");
            ticket.Status = status; ticket.Priority = priority;
        }
        else ticket.Status = "Open";
        var message = new TicketMessageRow { TicketId = id, AuthorId = actor, Text = Text(text, 5000, "Відповідь"), CreatedAt = rules.Now }; db.TicketMessages.Add(message);
        if (staff) await rules.Notify(ticket.UserId, $"support:{message.Id}", "Відповідь підтримки", message.Text, ct);
        await db.SaveChangesAsync(ct);
    }
}
