using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Groups.Domain;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;

namespace MathHub.Infrastructure.Groups;

public sealed record CohortSettingsCommand(int Version, AgeCohortDefinition[] Cohorts);
public sealed class CohortSettingsService(MathHubDbContext db, MathHub.Infrastructure.Integration.IntegrationService rules)
{
    public async Task<object> GetAsync(CancellationToken ct)
    {
        var version = await db.CohortPolicies.Where(p => p.Id == 1).Select(p => p.Version).SingleAsync(ct);
        var cohorts = await db.AgeCohorts.AsNoTracking().Where(c => c.Revision == version).OrderBy(c => c.MinAge).Select(c => new AgeCohortDefinition(c.Name,c.MinAge,c.MaxAge)).ToListAsync(ct);
        return new { version, cohorts };
    }

    public async Task<AgeCohortRow> ResolveAsync(int age, CancellationToken ct)
    {
        // Resolvers share a lock; policy changes take an exclusive lock until commit.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(610061)", ct);
        var version = await db.CohortPolicies.Where(p => p.Id == 1).Select(p => p.Version).SingleAsync(ct);
        return await db.AgeCohorts.AsNoTracking().SingleOrDefaultAsync(c => c.Revision == version && c.MinAge <= age && c.MaxAge >= age,ct)
            ?? throw new RequestRejectedException(ErrorKind.Conflict,"cohorts.missing","Для цього віку не налаштовано когорту.");
    }

    public async Task<object> SaveAsync(Guid actor, CohortSettingsCommand command, CancellationToken ct)
    {
        if(command.Cohorts is null) throw new RequestRejectedException(ErrorKind.Validation,"cohorts.invalid","Додайте вікові когорти.");
        var definitions = AgeCohortPolicy.Validate(command.Cohorts);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(610061)",ct);
        var policy = await db.CohortPolicies.SingleAsync(p => p.Id == 1,ct);
        if(policy.Version != command.Version) throw new RequestRejectedException(ErrorKind.Conflict,"cohorts.version","Налаштування вже змінилися. Оновіть сторінку й повторіть редагування.");
        var previous = await db.AgeCohorts.Where(c => c.Revision == policy.Version).OrderBy(c => c.MinAge).Select(c => new AgeCohortDefinition(c.Name,c.MinAge,c.MaxAge)).ToListAsync(ct);
        if(previous.SequenceEqual(definitions)) return await GetAsync(ct);
        policy.Version++;
        db.AgeCohorts.AddRange(definitions.Select(c => new AgeCohortRow { Revision=policy.Version,Name=c.Name,MinAge=c.MinAge,MaxAge=c.MaxAge }));
        rules.Audit(actor,"cohorts.update",Guid.Empty);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return await GetAsync(ct);
    }
}
