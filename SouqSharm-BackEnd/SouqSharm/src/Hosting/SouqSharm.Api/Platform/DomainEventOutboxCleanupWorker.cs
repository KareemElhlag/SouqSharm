using SouqSharm.SharedKernel.Infrastructure.Events;

namespace SouqSharm.Api.Platform;

/// <summary>
/// Runs the domain-event outbox retention clean-up (see DomainEventOutboxCleanup): Dispatched and processed history
/// past its retention, Dead rows past their manual-inspection window, in small batches. Pending rows are never
/// touched. A failed run is logged and retried at the next interval; several instances are safe because every batch
/// claims its rows with SKIP LOCKED, exactly like the dispatchers.
/// </summary>
internal sealed partial class DomainEventOutboxCleanupWorker(
    IServiceScopeFactory scopes,
    DomainEventOutboxSettings settings,
    ILogger<DomainEventOutboxCleanupWorker> logger) : BackgroundService
{
    // Staggered behind the other daily clean-ups (notifications 1 minute, identity 2) so they do not start together.
    private static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.CleanupEnabled)
        {
            LogDisabled(logger);
            return;
        }

        await Task.Delay(FirstRunDelay, stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider
                    .GetRequiredService<DomainEventOutboxCleanup>()
                    .RunOnceAsync(stoppingToken)
                    .ConfigureAwait(false);
                LogCleaned(logger, result.Dispatched, result.Dead, result.Processed);
                if (result.BatchCapReached)
                {
                    LogCapped(logger, settings.CleanupMaxBatchesPerRun, settings.CleanupBatchSize);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }

            await Task.Delay(TimeSpan.FromHours(settings.CleanupIntervalHours), stoppingToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Domain event outbox retention clean-up is disabled (DomainEvents:Outbox:CleanupEnabled=false).")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Domain event outbox clean-up removed {Dispatched} dispatched, {Dead} dead and {Processed} processed row(s).")]
    private static partial void LogCleaned(ILogger logger, int dispatched, int dead, int processed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Domain event outbox clean-up hit the per-run cap ({MaxBatches} batch(es) of {BatchSize}); the rest goes on the next run.")]
    private static partial void LogCapped(ILogger logger, int maxBatches, int batchSize);

    [LoggerMessage(Level = LogLevel.Error, Message = "Domain event outbox clean-up failed; it runs again at the next interval.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
