using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Events;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Transactional outbox writer: before a save, every domain event raised by a tracked aggregate becomes a
/// platform.domain_event_outbox row added to the same DbContext, so the row is inserted by the same SaveChanges and
/// commits or rolls back with the work that raised it. That holds for a plain SaveChanges (EF wraps it in one
/// transaction), inside ExecuteInTransactionAsync (same explicit transaction), and for a context that joined an
/// ambient transaction (it already switched to the shared connection/transaction before saving). After commit,
/// DomainEventOutboxDispatcher delivers the stored events to their consumers with retries; nothing is dispatched
/// from memory anymore, so a crash after commit cannot lose an event. Events are cleared from the aggregate only
/// after the save succeeds: a failed save keeps both the events and the tracked outbox rows for a retry.
/// Synchronous SaveChanges is allowed for the same reason: storing the row needs no async handler.
/// </summary>
public sealed class DomainEventsInterceptor(IClock clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        StoreRaisedEvents(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        StoreRaisedEvents(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        ClearRaisedEvents(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        ClearRaisedEvents(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private void StoreRaisedEvents(DbContext? context)
    {
        var aggregates = CollectAggregatesWithEvents(context);
        if (aggregates.Count == 0 || context is null)
        {
            return;
        }

        if (context.Model.FindEntityType(typeof(DomainEventOutboxEntry)) is null)
        {
            // Fail loudly: silently dispatching from memory (or dropping) is the bug the outbox exists to fix.
            throw new InvalidOperationException(
                $"{context.GetType().Name} does not map the domain event outbox, so raised events cannot be stored " +
                "atomically. Derive from ModuleDbContext or call ApplyDomainEventOutbox in OnModelCreating.");
        }

        var now = clock.UtcNow;
        var alreadyTracked = context.ChangeTracker.Entries<DomainEventOutboxEntry>()
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var storing = new Dictionary<Guid, DomainEventOutboxEntry>();
        foreach (var domainEvent in aggregates.SelectMany(a => a.DomainEvents))
        {
            var entry = DomainEventOutboxEntry.From(domainEvent, now);
            if (storing.TryGetValue(domainEvent.EventId, out var first))
            {
                // The same event raised twice is stored once; two different events sharing an id is a bug and
                // must fail the save loudly instead of silently dropping one of them.
                if (first.EventType != entry.EventType || first.Payload != entry.Payload)
                {
                    throw new InvalidOperationException(
                        $"Two different domain events share EventId {domainEvent.EventId}; event ids must be unique.");
                }

                continue;
            }

            storing.Add(domainEvent.EventId, entry);

            // A second save in the same transaction must not store the same event twice; the row from the first
            // save is still tracked (and its primary key is the event id, so a duplicate would fail the save).
            if (alreadyTracked.Add(domainEvent.EventId))
            {
                context.Add(entry);
            }
        }
    }

    private static void ClearRaisedEvents(DbContext? context)
    {
        foreach (var aggregate in CollectAggregatesWithEvents(context))
        {
            aggregate.ClearDomainEvents();
        }
    }

    private static List<IHasDomainEvents> CollectAggregatesWithEvents(DbContext? context) =>
        context is null
            ? []
            : context.ChangeTracker.Entries<IHasDomainEvents>()
                .Select(entry => entry.Entity)
                .Where(aggregate => aggregate.DomainEvents.Count > 0)
                .ToList();
}
