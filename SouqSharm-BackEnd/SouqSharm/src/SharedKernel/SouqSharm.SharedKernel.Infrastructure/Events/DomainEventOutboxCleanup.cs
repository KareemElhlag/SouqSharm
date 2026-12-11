using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Settings;

namespace SouqSharm.SharedKernel.Infrastructure.Events;

/// <summary>What one retention clean-up run removed. <see cref="BatchCapReached"/> means rows remain for the next run.</summary>
public readonly record struct DomainEventOutboxCleanupResult(int Dispatched, int Dead, int Processed, bool BatchCapReached);

/// <summary>
/// Retention for the domain-event outbox tables (ADR-0013), run on a timer by the host worker. The dispatcher only
/// ever claims Pending rows, so final rows are pure history: Dispatched rows go after
/// <see cref="DomainEventOutboxSettings.DispatchedRetentionDays"/>, Dead rows are kept
/// <see cref="DomainEventOutboxSettings.DeadRetentionDays"/> for manual inspection/replay, and processed records go
/// after <see cref="DomainEventOutboxSettings.ProcessedRetentionDays"/>.
///
/// Pending rows are never deleted, however old: an old Pending row is undelivered work, not history. A processed
/// record is likewise kept while its event is still Pending, because that record is what stops a redelivery from
/// re-invoking a consumer that already succeeded. Automatic redelivery is bounded by the Pending lifetime (attempts
/// exhaust in minutes of backoff; after Dispatched/Dead the dispatcher never claims the row again), so the processed
/// retention is far beyond any automatic redelivery window: only a manual replay of an event older than the
/// retention could re-invoke its consumers, and the payload needed for that replay is deleted on the same schedule.
/// A Dead row with no death time (stored before the column existed and not backfilled) is kept: unknown age is
/// never deleted.
///
/// Each batch is one DELETE statement claiming its rows with FOR UPDATE SKIP LOCKED - the dispatchers' own pattern -
/// so several API instances clean disjoint batches and no batch holds locks beyond its own short transaction.
/// </summary>
public sealed class DomainEventOutboxCleanup(
    PlatformSettingsDbContext context,
    IClock clock,
    DomainEventOutboxSettings settings)
{
    /// <summary>One run: every category drained in bounded batches, or stopped at the per-run batch cap.</summary>
    public async Task<DomainEventOutboxCleanupResult> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var dispatchedBefore = now.AddDays(-settings.DispatchedRetentionDays);
        var deadBefore = now.AddDays(-settings.DeadRetentionDays);
        var processedBefore = now.AddDays(-settings.ProcessedRetentionDays);

        var (dispatched, dispatchedCapped) = await DeleteInBatchesAsync(
            batch => context.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM platform.domain_event_outbox
                WHERE id IN (
                    SELECT id FROM platform.domain_event_outbox
                    WHERE status = 'Dispatched' AND dispatched_at_utc < {dispatchedBefore}
                    ORDER BY dispatched_at_utc, id
                    LIMIT {batch}
                    FOR UPDATE SKIP LOCKED)
                """,
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        var (dead, deadCapped) = await DeleteInBatchesAsync(
            batch => context.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM platform.domain_event_outbox
                WHERE id IN (
                    SELECT id FROM platform.domain_event_outbox
                    WHERE status = 'Dead' AND dead_at_utc IS NOT NULL AND dead_at_utc < {deadBefore}
                    ORDER BY dead_at_utc, id
                    LIMIT {batch}
                    FOR UPDATE SKIP LOCKED)
                """,
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        // ctid, not the (consumer, event_id) key: one physical row per claim, no key round-trip.
        var (processed, processedCapped) = await DeleteInBatchesAsync(
            batch => context.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM platform.domain_event_processed
                WHERE ctid IN (
                    SELECT p.ctid FROM platform.domain_event_processed p
                    WHERE p.processed_at_utc < {processedBefore}
                      AND NOT EXISTS (
                          SELECT 1 FROM platform.domain_event_outbox o
                          WHERE o.id = p.event_id AND o.status = 'Pending')
                    ORDER BY p.processed_at_utc, p.consumer, p.event_id
                    LIMIT {batch}
                    FOR UPDATE SKIP LOCKED)
                """,
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        return new DomainEventOutboxCleanupResult(
            dispatched, dead, processed, dispatchedCapped || deadCapped || processedCapped);
    }

    /// <summary>
    /// Repeats one batched delete until a short batch says the category is drained, or the per-run cap stops it.
    /// Every call is its own statement, hence its own transaction: locks live for one batch, never for the run.
    /// </summary>
    private async Task<(int Deleted, bool Capped)> DeleteInBatchesAsync(
        Func<int, Task<int>> deleteBatch,
        CancellationToken cancellationToken)
    {
        var total = 0;
        for (var batch = 0; batch < settings.CleanupMaxBatchesPerRun; batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var deleted = await deleteBatch(settings.CleanupBatchSize).ConfigureAwait(false);
            total += deleted;
            if (deleted < settings.CleanupBatchSize)
            {
                return (total, false);
            }
        }

        return (total, true);
    }
}
