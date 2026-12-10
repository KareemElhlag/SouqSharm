using SouqSharm.SharedKernel.Infrastructure.Events;

namespace SouqSharm.Api.Platform;

/// <summary>
/// Runs the domain-event outbox dispatcher: stored events are delivered to their consumers after commit, with
/// retries and a Dead state (see DomainEventOutboxDispatcher). A full batch loops at once; otherwise it polls.
/// A failed round is logged and retried at the next poll; events are never lost because they are stored rows.
/// </summary>
internal sealed partial class DomainEventOutboxWorker(
    IServiceScopeFactory scopes,
    DomainEventOutboxSettings settings,
    ILogger<DomainEventOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger, settings.PollSeconds, settings.BatchSize);
        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = 0;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                claimed = await scope.ServiceProvider
                    .GetRequiredService<DomainEventOutboxDispatcher>()
                    .DispatchOnceAsync(stoppingToken)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }

            if (claimed < settings.BatchSize)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(settings.PollSeconds), stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Domain event outbox dispatcher started (poll {PollSeconds}s, batch {BatchSize}).")]
    private static partial void LogStarted(ILogger logger, int pollSeconds, int batchSize);

    [LoggerMessage(Level = LogLevel.Error, Message = "Domain event outbox dispatch round failed; retrying at the next poll.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
