using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedKernel.Infrastructure.Events;

/// <summary>
/// <see cref="IDomainEventIdempotency"/> on platform.domain_event_processed, written through the consumer's own
/// module DbContext (every ModuleDbContext maps the table), so the processed record commits or rolls back with the
/// consumer's work in one SaveChanges/transaction.
/// </summary>
public sealed class DomainEventIdempotency(IClock clock) : IDomainEventIdempotency
{
    public async Task<bool> HasProcessedAsync(
        IUnitOfWork unitOfWork,
        string consumer,
        Guid eventId,
        CancellationToken cancellationToken = default)
    {
        var context = ContextOf(unitOfWork);
        ArgumentException.ThrowIfNullOrWhiteSpace(consumer);
        return context.ChangeTracker.Entries<ProcessedDomainEvent>()
                .Any(entry => entry.Entity.Consumer == consumer && entry.Entity.EventId == eventId)
            || await context.Set<ProcessedDomainEvent>()
                .AnyAsync(e => e.Consumer == consumer && e.EventId == eventId, cancellationToken)
                .ConfigureAwait(false);
    }

    public void MarkProcessed(IUnitOfWork unitOfWork, string consumer, Guid eventId)
    {
        var context = ContextOf(unitOfWork);
        var alreadyTracked = context.ChangeTracker.Entries<ProcessedDomainEvent>()
            .Any(entry => entry.Entity.Consumer == consumer && entry.Entity.EventId == eventId);
        if (!alreadyTracked)
        {
            context.Add(new ProcessedDomainEvent(consumer, eventId, clock.UtcNow));
        }
    }

    private static DbContext ContextOf(IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        return unitOfWork as DbContext
            ?? throw new ArgumentException(
                "The unit of work must be a module DbContext so the processed record can join its transaction.",
                nameof(unitOfWork));
    }
}
