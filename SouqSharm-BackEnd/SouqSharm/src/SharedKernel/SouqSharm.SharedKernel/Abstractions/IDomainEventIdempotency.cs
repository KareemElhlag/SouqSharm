namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Idempotency helper for domain event consumers. Delivery is at-least-once: a consumer can see the same event again
/// (for example when the process dies after the consumer committed but before the dispatcher recorded the delivery),
/// so a consumer that writes must be safe to run twice. The dispatcher already skips a consumer it recorded as done;
/// this helper closes the remaining window for database-writing consumers: check
/// <see cref="HasProcessedAsync"/> first, do the work through the module unit of work, call
/// <see cref="MarkProcessed"/> and save once, so the processed record commits in the same transaction as the work.
/// If that save fails, neither the work nor the record exists and the redelivery runs the consumer again.
/// The consumer name is the handler's identity: use <c>GetType().FullName</c> (the same name the dispatcher records).
/// </summary>
public interface IDomainEventIdempotency
{
    /// <summary>True when this consumer already finished this event (its processed record is committed or tracked).</summary>
    Task<bool> HasProcessedAsync(IUnitOfWork unitOfWork, string consumer, Guid eventId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds the processed record to the unit of work's next save. Call it with the work it protects, in the same
    /// SaveChanges/transaction; after that save succeeds the consumer must not throw for this event.
    /// </summary>
    void MarkProcessed(IUnitOfWork unitOfWork, string consumer, Guid eventId);
}
