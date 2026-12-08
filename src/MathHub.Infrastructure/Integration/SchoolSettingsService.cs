using MathHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;
namespace MathHub.Infrastructure.Integration;
public sealed class SchoolSettingsService(MathHubDbContext db)
{
    public async Task<SchoolSettingsRow> Get(CancellationToken ct) => await db.SchoolSettings.AsNoTracking().SingleAsync(ct);
    public async Task Save(Guid actor,SchoolSettingsRow command,IntegrationService rules,CancellationToken ct)
    {
        if(command.RetakeDays is <1 or >365 || command.ReservationMinutes is <1 or >120) throw Error("Повтор: 1–365 діб; резерв: 1–120 хвилин.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await db.SchoolSettings.FromSqlRaw("SELECT * FROM platform.school_settings WHERE id=1 FOR UPDATE").SingleAsync(ct);
        if(row.Version!=command.Version) throw Error("Налаштування вже змінено. Оновіть сторінку.",MathHub.SharedKernel.Application.ErrorKind.Conflict);
        row.RetakeDays=command.RetakeDays;row.ReservationMinutes=command.ReservationMinutes;row.Version++;
        rules.Audit(actor,"school.settings",Guid.Empty);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public static async Task Initialize(MathHubDbContext db,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610042)",ct);
        if(!await db.SchoolSettings.AnyAsync(ct))
        {
            db.SchoolSettings.Add(new());
            foreach(var co in await db.Courses.Where(x=>x.ComparisonPrice==null && x.Format=="Group").ToListAsync(ct))
            {
                co.ComparisonPrice=decimal.Ceiling(co.PricePerLesson/0.65m/50)*50;
                if(co.Context=="proficient")co.Purpose="Nmt";
                if(co.Context=="master")co.Purpose="Olympiad";
            }
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
