using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary><see cref="IAuditLog"/> on PostgreSQL: one row per event, saved right away (its own small transaction).</summary>
public sealed class AuditLog(AuditDbContext context, IClock clock, IServiceProvider services) : IAuditLog
{
    public async Task RecordAsync(
        string action,
        string? entityType = null,
        string? entityId = null,
        IReadOnlyDictionary<string, string?>? details = null,
        Guid? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        context.Entries.Add(AuditValues.Entry(services, clock.UtcNow, action, entityType, entityId, AuditValues.Json(details), actorUserId));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
