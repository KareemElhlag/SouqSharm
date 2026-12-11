using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;

/// <summary>What one retention clean-up run removed. <see cref="BatchCapReached"/> means rows remain for the next run.</summary>
internal readonly record struct NotificationCleanupResult(int Notifications, int Messages, bool BatchCapReached);

/// <summary>
/// Once a day: deletes read notifications and finished outbox rows past their retention
/// (<see cref="OutboxSettings.ReadNotificationRetentionDays"/> /
/// <see cref="OutboxSettings.CompletedMessageRetentionDays"/>). Unread notifications and Pending outbox rows are
/// never deleted, however old: an unread notice is still the user's inbox, and a Pending row is undelivered work,
/// not history. A finished row with no completion time is likewise kept: unknown age is never deleted.
///
/// Each batch is one DELETE statement claiming its rows with FOR UPDATE SKIP LOCKED - the dispatchers' and the
/// domain-event outbox clean-up's pattern - so several API instances clean disjoint batches, no batch holds locks
/// beyond its own short transaction, and a run after a long accumulation stops at the per-category batch cap
/// instead of deleting unboundedly in one statement.
/// </summary>
internal sealed partial class NotificationCleanup(
    IServiceScopeFactory scopes,
    OutboxSettings settings,
    ILogger<NotificationCleanup> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(FirstRunDelay, stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await RunOnceAsync(stoppingToken).ConfigureAwait(false);
                LogCleaned(logger, result.Notifications, result.Messages);
                if (result.BatchCapReached)
                {
                    LogCapped(logger, settings.CleanupMaxBatchesPerRun, settings.CleanupBatchSize);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }

            await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
        }
    }

    internal async Task<NotificationCleanupResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
        var readBefore = now.AddDays(-settings.ReadNotificationRetentionDays);
        var completedBefore = now.AddDays(-settings.CompletedMessageRetentionDays);

        var (notifications, notificationsCapped) = await DeleteInBatchesAsync(
            batch => db.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM notifications.notifications
                WHERE id IN (
                    SELECT id FROM notifications.notifications
                    WHERE read_at_utc IS NOT NULL AND read_at_utc < {readBefore}
                    ORDER BY read_at_utc, id
                    LIMIT {batch}
                    FOR UPDATE SKIP LOCKED)
                """,
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        var (messages, messagesCapped) = await DeleteInBatchesAsync(
            batch => db.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM notifications.outbox_messages
                WHERE id IN (
                    SELECT id FROM notifications.outbox_messages
                    WHERE status <> 'Pending' AND completed_at_utc < {completedBefore}
                    ORDER BY completed_at_utc, id
                    LIMIT {batch}
                    FOR UPDATE SKIP LOCKED)
                """,
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        return new NotificationCleanupResult(notifications, messages, notificationsCapped || messagesCapped);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification clean-up removed {Notifications} notification(s) and {Messages} outbox message(s).")]
    private static partial void LogCleaned(ILogger logger, int notifications, int messages);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Notification clean-up hit the per-run cap ({MaxBatches} batch(es) of {BatchSize}); the rest goes on the next run.")]
    private static partial void LogCapped(ILogger logger, int maxBatches, int batchSize);

    [LoggerMessage(Level = LogLevel.Error, Message = "Notification clean-up failed; it runs again tomorrow.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
