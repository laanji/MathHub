using System.Security.Claims;
using MathHub.Infrastructure.Groups;
using MathHub.Infrastructure.Integration;
using MathHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MathHub.Api.Endpoints;

public static class CoreCompletionEndpoints
{
    public static void MapCoreCompletion(this WebApplication app)
    {
        var admin=app.MapGroup("/api/management").RequireAuthorization(p=>p.RequireRole("Administrator"));
        admin.MapGet("/age-cohorts",async (CohortSettingsService service,CancellationToken ct)=>await service.GetAsync(ct));
        admin.MapPut("/age-cohorts",async (CohortSettingsCommand command,HttpContext context,CohortSettingsService service,CancellationToken ct)
            =>await service.SaveAsync(Guid.Parse(context.User.FindFirstValue("sub")!),command,ct));
        admin.MapGet("/mail",async (MailSettings settings,MathHubDbContext db,CancellationToken ct)=>new {
            mode=settings.Mode,transport=settings.Mode=="Smtp"?"SMTP with TLS":"Local JSON",
            pending=await db.MailOutbox.CountAsync(x=>x.SentAt==null && !x.Cancelled,ct),
            sent=await db.MailOutbox.CountAsync(x=>x.SentAt!=null,ct),
            deferred=await db.MailOutbox.CountAsync(x=>x.SentAt==null && !x.Cancelled && x.Attempts>0,ct)
        });
    }
}
