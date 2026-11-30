using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;

/// <summary>Once a day: deletes read notifications and finished outbox rows past their retention.</summary>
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
                var (notifications, messages) = await RunOnceAsync(stoppingToken).ConfigureAwait(false);
                LogCleaned(logger, notifications, messages);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }

            await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
        }
    }

    internal async Task<(int Notifications, int Messages)> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
        var readBefore = now.AddDays(-settings.ReadNotificationRetentionDays);
        var completedBefore = now.AddDays(-settings.CompletedMessageRetentionDays);

        var notifications = await db.Notifications
            .Where(n => n.ReadAtUtc != null && n.ReadAtUtc < readBefore)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        var messages = await db.OutboxMessages
            .Where(m => m.Status != OutboxStatus.Pending && m.CompletedAtUtc < completedBefore)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        return (notifications, messages);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification clean-up removed {Notifications} notification(s) and {Messages} outbox message(s).")]
    private static partial void LogCleaned(ILogger logger, int notifications, int messages);

    [LoggerMessage(Level = LogLevel.Error, Message = "Notification clean-up failed; it runs again tomorrow.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
