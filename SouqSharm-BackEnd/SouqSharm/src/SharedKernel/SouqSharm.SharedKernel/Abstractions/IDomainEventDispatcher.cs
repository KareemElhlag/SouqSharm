using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Publishes domain events to their in-process handlers immediately, in memory. This is NOT the reliable delivery
/// path: events raised on aggregates are stored in the transactional outbox on save and delivered after commit by
/// the outbox dispatcher. Use this only for an explicit immediate dispatch that may be lost on failure; domain code
/// only calls <c>Raise(...)</c>.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}

/// <summary>
/// Handles one domain event type. Implementations in a module's Application assembly are registered
/// automatically by AddHandlersFromAssembly; several handlers per event are allowed.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
