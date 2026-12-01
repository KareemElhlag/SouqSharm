namespace SouqSharm.SharedKernel.Domain;

/// <summary>
/// The entry point of an aggregate. Only aggregate roots raise domain events
/// and only they are loaded/saved through repositories.
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    /// <summary>Required by EF Core materialization.</summary>
    protected AggregateRoot()
    {
    }

    /// <summary>
    /// Row version for optimistic concurrency. Set by the database on every save (PostgreSQL <c>xmin</c>, mapped once for
    /// every aggregate by the shared model convention); a save based on an older version fails as a conflict.
    /// See docs/build/12-concurrency-and-transactions.md.
    /// </summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
