using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Infrastructure.Events;

/// <summary>Lifecycle of one stored domain event: waiting, delivered to every registered consumer, or given up.</summary>
public enum DomainEventOutboxStatus
{
    Pending = 0,
    Dispatched = 1,
    Dead = 2,
}

/// <summary>
/// One row of platform.domain_event_outbox: a domain event stored in the same transaction as the work that raised it,
/// delivered to its consumers after commit by <see cref="DomainEventOutboxDispatcher"/>. The primary key is the
/// event's own <see cref="IDomainEvent.EventId"/>, so storing the same event twice is a key conflict, never a
/// duplicate delivery. Every module DbContext maps this table (see DomainEventOutboxModelBuilderExtensions) but only
/// PlatformSettingsDbContext creates or migrates it: the producing context inserts the row inside its own
/// transaction, which is what makes the save atomic without a dual-write.
/// </summary>
public sealed class DomainEventOutboxEntry
{
    public const int MaxEventTypeLength = 512;
    public const int MaxErrorLength = 1000;
    public const int MaxAttempts = 10;

    private DomainEventOutboxEntry()
    {
        EventType = string.Empty;
        Payload = string.Empty;
    }

    private DomainEventOutboxEntry(IDomainEvent domainEvent, string eventType, string payload, DateTimeOffset now)
    {
        Id = domainEvent.EventId;
        EventType = eventType;
        Payload = payload;
        OccurredOnUtc = domainEvent.OccurredOnUtc;
        CreatedAtUtc = now;
        NextAttemptAtUtc = now;
        Status = DomainEventOutboxStatus.Pending;
    }

    /// <summary>The event id.</summary>
    public Guid Id { get; private set; }

    /// <summary>"Full.Type.Name, AssemblyName" (no version): resolved back to the event type at dispatch time.</summary>
    public string EventType { get; private set; }

    /// <summary>The event as JSON (see DomainEventSerializer). Never logged.</summary>
    public string Payload { get; private set; }

    public DateTimeOffset OccurredOnUtc { get; private set; }

    /// <summary>When the producing save stored the row; the dispatcher's FIFO order.</summary>
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DomainEventOutboxStatus Status { get; private set; }

    /// <summary>Failed delivery rounds so far.</summary>
    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAtUtc { get; private set; }

    public DateTimeOffset? DispatchedAtUtc { get; private set; }

    /// <summary>
    /// When the last failed round gave up and the entry became Dead; the retention clock for manual inspection
    /// (see DomainEventOutboxCleanup). Null while Pending/Dispatched, and on Dead rows stored before this column
    /// existed until the migration backfills them: an unknown death time is never deleted by retention.
    /// </summary>
    public DateTimeOffset? DeadAtUtc { get; private set; }

    /// <summary>Exception type and message of the last failed round, truncated. Never contains the payload.</summary>
    public string? LastError { get; private set; }

    /// <summary>Stores an event as a Pending row. Normally called by DomainEventsInterceptor inside the producing save.</summary>
    public static DomainEventOutboxEntry From(IDomainEvent domainEvent, DateTimeOffset now)
    {
        var (eventType, payload) = DomainEventSerializer.Serialize(domainEvent);
        return new DomainEventOutboxEntry(domainEvent, eventType, payload, now);
    }

    internal void MarkDispatched(DateTimeOffset now)
    {
        EnsurePending();
        Status = DomainEventOutboxStatus.Dispatched;
        DispatchedAtUtc = now;
        LastError = null;
    }

    /// <summary>
    /// Records a failed round and schedules the next one with exponential backoff
    /// (base delay doubling per attempt, capped); after <see cref="MaxAttempts"/> failed rounds the event is Dead
    /// and stays for manual inspection/replay instead of being dropped.
    /// </summary>
    internal void MarkFailed(string error, DateTimeOffset now, TimeSpan baseDelay, TimeSpan maxDelay)
    {
        EnsurePending();
        Attempts++;
        LastError = string.IsNullOrWhiteSpace(error)
            ? "unknown"
            : error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
        if (Attempts >= MaxAttempts)
        {
            Status = DomainEventOutboxStatus.Dead;
            DeadAtUtc = now;
            return;
        }

        var delay = TimeSpan.FromTicks(Math.Min(maxDelay.Ticks, baseDelay.Ticks << Math.Min(Attempts - 1, 20)));
        NextAttemptAtUtc = now + delay;
    }

    private void EnsurePending()
    {
        if (Status != DomainEventOutboxStatus.Pending)
        {
            throw new InvalidOperationException($"Domain event outbox entry {Id} is already {Status}.");
        }
    }
}

/// <summary>
/// One row of platform.domain_event_processed: proof that one consumer finished one event. The dispatcher checks it
/// before invoking a consumer and records it after the consumer succeeds, so a redelivery (a sibling consumer
/// failed, or the process died) never re-invokes a consumer that already succeeded. A consumer can also write its
/// own row inside its work transaction through IDomainEventIdempotency, which closes the crash window between the
/// consumer's commit and the dispatcher's record.
/// </summary>
public sealed class ProcessedDomainEvent
{
    public const int MaxConsumerLength = 512;

    private ProcessedDomainEvent()
    {
        Consumer = string.Empty;
    }

    public ProcessedDomainEvent(string consumer, Guid eventId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(consumer);
        if (consumer.Length > MaxConsumerLength)
        {
            throw new ArgumentException($"Consumer name is longer than {MaxConsumerLength} characters.", nameof(consumer));
        }

        Consumer = consumer;
        EventId = eventId;
        ProcessedAtUtc = now;
    }

    /// <summary>The consumer identity: the handler type's full name.</summary>
    public string Consumer { get; private set; }

    public Guid EventId { get; private set; }

    public DateTimeOffset ProcessedAtUtc { get; private set; }
}
