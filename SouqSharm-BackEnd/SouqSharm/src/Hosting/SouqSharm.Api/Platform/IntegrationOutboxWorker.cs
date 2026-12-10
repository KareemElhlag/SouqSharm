using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Integrations;

namespace SouqSharm.Api.Platform;

/// <summary>Runs the dispatcher every minute, only when at least one sender is registered.</summary>
internal sealed partial class IntegrationOutboxWorker(IServiceScopeFactory scopes, IEnumerable<IOutboundIntegrationSender> senders, ILogger<IntegrationOutboxWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!senders.Any())
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IntegrationOutboxDispatcher>().DispatchOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Integration outbox dispatch failed; retrying at the next tick.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

