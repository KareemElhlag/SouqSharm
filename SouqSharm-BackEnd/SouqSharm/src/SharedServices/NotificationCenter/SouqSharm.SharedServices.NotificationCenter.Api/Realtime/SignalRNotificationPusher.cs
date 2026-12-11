using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;

namespace SouqSharm.SharedServices.NotificationCenter.Api.Realtime;

/// <summary>
/// Pushes a saved notification to its owner's live connections (<c>Clients.User</c> — every device of that
/// user, no one else). Best-effort by contract: any failure is logged and swallowed, because the inbox row
/// is already the durable record and the client re-reads it after reconnecting. With a Redis backplane
/// configured this reaches connections held by other API instances; without one it reaches this instance only,
/// which is correct for the single-instance deployment.
/// </summary>
public sealed partial class SignalRNotificationPusher(
    IHubContext<NotificationsHub> hub,
    ILogger<SignalRNotificationPusher> logger) : IRealtimeNotificationPusher
{
    public async Task PushAsync(RealtimeNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var message = new NotificationPushMessage(
            notification.Id,
            notification.Type,
            notification.Title,
            notification.Body,
            notification.Data,
            notification.CreatedAtUtc,
            notification.ReadAtUtc);

        try
        {
            await hub.Clients
                .User(notification.UserId.ToString())
                .SendAsync(NotificationsHub.NotificationReceivedMethod, message, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The notification is saved; a dead transport must not fail the save or re-send the email.
            LogPushFailed(logger, exception, notification.Id, notification.Type);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Realtime push failed for notification {NotificationId} ({TemplateKey}); it stays in the inbox.")]
    private static partial void LogPushFailed(ILogger logger, Exception exception, Guid notificationId, string templateKey);
}
