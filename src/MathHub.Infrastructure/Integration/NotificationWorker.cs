using System.Text.Json;
using MathHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MathHub.Infrastructure.Integration;
// Database-backed outbox; a stable filename makes local delivery safe to retry.
public sealed class NotificationWorker(IServiceScopeFactory scopes, ILogger<NotificationWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<MathHubDbContext>(); var rules = scope.ServiceProvider.GetRequiredService<IntegrationService>(); var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
                await using var tx = await db.Database.BeginTransactionAsync(stoppingToken);
                await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610052)", stoppingToken);
                var upcoming = await db.Lessons.Where(x => x.Status == "Scheduled" && x.StartsAt > rules.Now && x.StartsAt <= rules.Now.AddHours(24)).ToListAsync(stoppingToken);
                foreach (var lesson in upcoming)
                    foreach (var uid in await db.Enrollments.Where(x => x.GroupId == lesson.GroupId && x.Status == "Active").Select(x => x.StudentId).ToListAsync(stoppingToken))
                    {
                        var threshold = lesson.StartsAt <= rules.Now.AddHours(1) ? "1h" : "24h";
                        await rules.Notify(uid, $"reminder:{lesson.Id}:{threshold}", "Наближається заняття", lesson.Title + ". Перевірте розклад у кабінеті.", stoppingToken);
                    }
                await db.SaveChangesAsync(stoppingToken);
                var pending = await db.Notices.Where(x => !x.EmailDelivered).Take(100).ToListAsync(stoppingToken);
                Directory.CreateDirectory(accounts.MailDirectory);
                foreach (var row in pending)
                {
                    var to = await db.Accounts.Where(x => x.Id == row.UserId).Select(x => x.Email).SingleAsync(stoppingToken);
                    await File.WriteAllTextAsync(Path.Combine(accounts.MailDirectory, $"notice-{row.Id:N}.json"), JsonSerializer.Serialize(new { to, row.Title, row.Body, row.CreatedAt }, new JsonSerializerOptions { WriteIndented = true }), stoppingToken);
                    row.EmailDelivered = true;
                }
                await db.SaveChangesAsync(stoppingToken); await tx.CommitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { log.LogWarning("Notification delivery deferred; it will be retried."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
