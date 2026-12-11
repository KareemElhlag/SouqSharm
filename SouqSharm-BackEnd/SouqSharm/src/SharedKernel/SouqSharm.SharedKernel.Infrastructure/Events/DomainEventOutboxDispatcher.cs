using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Settings;

namespace SouqSharm.SharedKernel.Infrastructure.Events;

/// <summary>
/// A handler wrapper that knows the real consumer's identity (the logging decorator wraps every registered
/// handler, so the dispatcher's processed-events record names the inner handler, not the decorator).
/// </summary>
internal interface IConsumerIdentity
{
    string ConsumerName { get; }
}

/// <summary>
/// Delivers stored domain events to their registered <see cref="IDomainEventHandler{TEvent}"/> consumers.
/// One round claims a batch of due Pending rows with FOR UPDATE SKIP LOCKED (several API instances never deliver
/// the same row at the same time), invokes each consumer that has not already processed the event, records the
/// processed rows, and marks the event Dispatched, or schedules the next attempt with exponential backoff, or Dead
/// after <see cref="DomainEventOutboxEntry.MaxAttempts"/> failed rounds. Delivery is at-least-once: consumers must
/// be idempotent (see IDomainEventIdempotency). An event with no registered consumer is Dispatched to nobody:
/// registering a consumer later does not replay events from before it existed. Order is FIFO by stored time as far
/// as possible; retries and parallel instances can reorder, so consumers must not depend on strict ordering.
/// The host runs this on a timer (DomainEventOutboxWorker); a failing consumer never fails the original request,
/// because delivery happens after that request committed.
/// </summary>
public sealed partial class DomainEventOutboxDispatcher(
    PlatformSettingsDbContext context,
    IServiceProvider services,
    IClock clock,
    DomainEventOutboxSettings settings,
    ILogger<DomainEventOutboxDispatcher> logger)
{
    private static readonly MethodInfo DeliverTypedMethod =
        typeof(DomainEventOutboxDispatcher).GetMethod(nameof(DeliverTypedAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly ConcurrentDictionary<Type, Func<DomainEventOutboxDispatcher, DomainEventOutboxEntry, IDomainEvent, CancellationToken, Task<string?>>> Invokers = new();

    /// <summary>One round; returns how many events were claimed (a full batch means: go again at once).</summary>
    public async Task<int> DispatchOnceAsync(CancellationToken cancellationToken = default)
    {
        return await context.ExecuteInTransactionAsync(
            async ct =>
            {
                var now = clock.UtcNow;
                var ids = await context.Database
                    .SqlQuery<Guid>($"""
                        SELECT id AS "Value" FROM platform.domain_event_outbox
                        WHERE status = 'Pending' AND next_attempt_at_utc <= {now}
                        ORDER BY created_at_utc, id
                        LIMIT {settings.BatchSize}
                        FOR UPDATE SKIP LOCKED
                        """)
                    .ToListAsync(ct)
                    .ConfigureAwait(false);
                if (ids.Count == 0)
                {
                    return 0;
                }

                var entries = await context.DomainEventOutbox
                    .Where(e => ids.Contains(e.Id))
                    .ToListAsync(ct)
                    .ConfigureAwait(false);
                entries.Sort((a, b) =>
                {
                    var byCreated = a.CreatedAtUtc.CompareTo(b.CreatedAtUtc);
                    return byCreated != 0 ? byCreated : a.Id.CompareTo(b.Id);
                });

                foreach (var entry in entries)
                {
                    await DeliverAsync(entry, ct).ConfigureAwait(false);
                }

                await context.SaveChangesAsync(ct).ConfigureAwait(false);
                return entries.Count;
            },

            // Consumer side effects must never be re-run by a conflict retry (the claimed rows are locked anyway).
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task DeliverAsync(DomainEventOutboxEntry entry, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var domainEvent = DomainEventSerializer.TryDeserialize(entry, out var error);
        if (domainEvent is null)
        {
            Fail(entry, error ?? "Unreadable domain event.", now);
            return;
        }

        var invoke = Invokers.GetOrAdd(domainEvent.GetType(), CreateInvoker);
        var failure = await invoke(this, entry, domainEvent, cancellationToken).ConfigureAwait(false);
        if (failure is null)
        {
            entry.MarkDispatched(clock.UtcNow);
            LogDispatched(logger, entry.EventType, entry.Id);
        }
        else
        {
            Fail(entry, failure, clock.UtcNow);
        }
    }

    private void Fail(DomainEventOutboxEntry entry, string error, DateTimeOffset now)
    {
        entry.MarkFailed(
            error,
            now,
            TimeSpan.FromSeconds(settings.BaseRetrySeconds),
            TimeSpan.FromSeconds(settings.MaxRetrySeconds));
        if (entry.Status == DomainEventOutboxStatus.Dead)
        {
            LogDead(logger, entry.EventType, entry.Id, entry.Attempts, entry.LastError);
        }
        else
        {
            LogRetry(logger, entry.EventType, entry.Id, entry.Attempts, entry.NextAttemptAtUtc, entry.LastError);
        }
    }

    private static Func<DomainEventOutboxDispatcher, DomainEventOutboxEntry, IDomainEvent, CancellationToken, Task<string?>> CreateInvoker(Type eventType) =>
        DeliverTypedMethod.MakeGenericMethod(eventType)
            .CreateDelegate<Func<DomainEventOutboxDispatcher, DomainEventOutboxEntry, IDomainEvent, CancellationToken, Task<string?>>>();

    /// <summary>
    /// Invokes every consumer that has not processed this event yet. One consumer failing does not stop the others
    /// in this round; the successful ones are recorded so the retry only re-invokes the failed one.
    /// Returns the first failure, or null when every consumer is done.
    /// </summary>
    private async Task<string?> DeliverTypedAsync<TEvent>(
        DomainEventOutboxEntry entry,
        IDomainEvent domainEvent,
        CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        string? failure = null;
        foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
        {
            var consumer = handler is IConsumerIdentity identity
                ? identity.ConsumerName
                : handler.GetType().FullName ?? handler.GetType().Name;

            var alreadyProcessed = context.ChangeTracker.Entries<ProcessedDomainEvent>()
                    .Any(e => e.Entity.Consumer == consumer && e.Entity.EventId == entry.Id)
                || await context.DomainEventProcessed
                    .AnyAsync(e => e.Consumer == consumer && e.EventId == entry.Id, cancellationToken)
                    .ConfigureAwait(false);
            if (alreadyProcessed)
            {
                continue;
            }

            try
            {
                await handler.HandleAsync((TEvent)domainEvent, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failure ??= $"{consumer}: {exception.GetType().Name}: {exception.Message}";
                continue;
            }

            // The consumer may have recorded itself inside its own work transaction; only add what is missing.
            var recordedByConsumer = await context.DomainEventProcessed
                .AnyAsync(e => e.Consumer == consumer && e.EventId == entry.Id, cancellationToken)
                .ConfigureAwait(false);
            if (!recordedByConsumer)
            {
                context.DomainEventProcessed.Add(new ProcessedDomainEvent(consumer, entry.Id, clock.UtcNow));
            }
        }

        return failure;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Domain event {EventType} {EventId} dispatched.")]
    private static partial void LogDispatched(ILogger logger, string eventType, Guid eventId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Domain event {EventType} {EventId} failed (attempt {Attempt}); next try at {NextAttempt}: {Error}")]
    private static partial void LogRetry(ILogger logger, string eventType, Guid eventId, int attempt, DateTimeOffset nextAttempt, string? error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Domain event {EventType} {EventId} is Dead after {Attempts} attempt(s): {Error}")]
    private static partial void LogDead(ILogger logger, string eventType, Guid eventId, int attempts, string? error);
}

public static class DomainEventOutboxServiceCollectionExtensions
{
    /// <summary>
    /// The domain-event outbox dispatcher and idempotency helper. The host also registers the worker that runs the
    /// dispatcher on a timer; without a worker, stored events stay Pending (never lost, never delivered).
    /// </summary>
    public static IServiceCollection AddDomainEventOutbox(this IServiceCollection services, DomainEventOutboxSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        settings ??= new DomainEventOutboxSettings();
        settings.Validate();
        services.AddSingleton(settings);
        services.AddScoped<DomainEventOutboxDispatcher>();
        services.AddScoped<DomainEventOutboxCleanup>();
        services.AddScoped<IDomainEventIdempotency, DomainEventIdempotency>();
        return services;
    }
}
