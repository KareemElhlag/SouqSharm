namespace SouqSharm.SharedKernel.Domain;

/// <summary>
/// Convenience base record for domain events.
/// The time is passed in (from <see cref="SouqSharm.SharedKernel.Abstractions.IClock"/>) so events stay testable.
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    protected DomainEvent(DateTimeOffset occurredOnUtc)
    {
        EventId = Guid.CreateVersion7(occurredOnUtc);
        OccurredOnUtc = occurredOnUtc;
    }

    public Guid EventId { get; init; }

    public DateTimeOffset OccurredOnUtc { get; init; }
}
