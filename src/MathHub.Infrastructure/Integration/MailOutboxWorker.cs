using MathHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MathHub.Infrastructure.Integration;

public sealed class MailOutboxWorker(IServiceScopeFactory scopes,MailSettings settings,ILogger<MailOutboxWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if(settings.Mode!="Smtp") return;
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(2));
        do
        {
            try
            {
                using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<MathHubDbContext>();
                var sender=scope.ServiceProvider.GetRequiredService<ISmtpDelivery>();
                for(var i=0;i<20;i++)
                {
                    await using var tx=await db.Database.BeginTransactionAsync(stoppingToken);
                    var now=DateTimeOffset.UtcNow;
                    var row=await db.MailOutbox.FromSqlInterpolated($"SELECT * FROM notifications.mail_outbox WHERE sent_at IS NULL AND NOT cancelled AND next_attempt_at<={now} ORDER BY created_at LIMIT 1 FOR UPDATE SKIP LOCKED").SingleOrDefaultAsync(stoppingToken);
                    if(row is null) break;
                    if(row.ExpiresAt<=now) {row.Cancelled=true;row.Body="";row.LastFailure="Expired";}
                    else
                    {
                        row.Attempts++;
                        try
                        {
                            await sender.SendAsync(row.Id,row.Recipient,row.Subject,row.Body,stoppingToken);
                            row.SentAt=DateTimeOffset.UtcNow;row.Body="";row.LastFailure=null;
                            if(row.Purpose=="Notice") await db.Notices.Where(n=>n.Id==row.Id).ExecuteUpdateAsync(s=>s.SetProperty(n=>n.EmailDelivered,true),stoppingToken);
                        }
                        catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){throw;}
                        catch(Exception)
                        {
                            row.LastFailure="SmtpUnavailable";row.NextAttemptAt=now.AddSeconds(Math.Min(300,Math.Pow(2,Math.Min(row.Attempts,8))));
                            log.LogWarning("SMTP delivery deferred. MessageId={MessageId}, Attempt={Attempt}",row.Id,row.Attempts);
                        }
                    }
                    await db.SaveChangesAsync(stoppingToken);await tx.CommitAsync(stoppingToken);db.ChangeTracker.Clear();
                }
            }
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception){log.LogWarning("Mail outbox processing deferred.");}
        } while(await timer.WaitForNextTickAsync(stoppingToken));
    }
}
