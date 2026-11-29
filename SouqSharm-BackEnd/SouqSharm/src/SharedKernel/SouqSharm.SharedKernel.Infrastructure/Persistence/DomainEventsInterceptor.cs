using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// After a successful SaveChangesAsync, collects the domain events raised by tracked aggregates,
/// clears them, and dispatches them through <see cref="IDomainEventDispatcher"/>.
/// Events are dispatched after commit (not in the same transaction); the Outbox will make this reliable later.
/// Synchronous SaveChanges is rejected when events are pending, because handlers are async.
/// </summary>
public sealed class DomainEventsInterceptor(IDomainEventDispatcher dispatcher) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (CollectAggregatesWithEvents(eventData.Context).Count > 0)
        {
            throw new InvalidOperationException("Aggregates raised domain events: use SaveChangesAsync so the events can be dispatched.");
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        var aggregates = CollectAggregatesWithEvents(eventData.Context);
        if (aggregates.Count > 0)
        {
            var events = aggregates.SelectMany(a => a.DomainEvents).ToList();
            foreach (var aggregate in aggregates)
            {
                aggregate.ClearDomainEvents();
            }

            await dispatcher.DispatchAsync(events, cancellationToken).ConfigureAwait(false);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken).ConfigureAwait(false);
    }

    private static List<IHasDomainEvents> CollectAggregatesWithEvents(DbContext? context) =>
        context is null
            ? []
            : context.ChangeTracker.Entries<IHasDomainEvents>()
                .Select(entry => entry.Entity)
                .Where(aggregate => aggregate.DomainEvents.Count > 0)
                .ToList();
}
