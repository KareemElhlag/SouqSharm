using SouqSharm.Commerce.Domain.Notifications;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Commerce.Application.Orders;

/// <summary>
/// In-app notices for purchase requests, like the booking notices: a new request to the store owner, every status
/// change to the customer. Best effort: a failure never undoes the request or the change, which are already saved.
/// </summary>
internal static class OrderNotices
{
    public static Task RequestedAsync(INotificationService notifications, OrderRequest order, Guid? storeOwnerId, CancellationToken cancellationToken) =>
        storeOwnerId is { } owner
            ? SendAsync(notifications, new NotificationRequest(owner, CommerceNotifications.OrderRequested, new Dictionary<string, string>
            {
                ["number"] = order.Number,
            }), cancellationToken)
            : Task.CompletedTask;

    public static Task StatusChangedAsync(INotificationService notifications, OrderRequest order, CancellationToken cancellationToken) =>
        SendAsync(notifications, new NotificationRequest(order.CustomerId, CommerceNotifications.OrderStatusChanged, new Dictionary<string, string>
        {
            ["number"] = order.Number,
            ["status"] = order.Status.ToString(),
        }), cancellationToken);

    private static async Task SendAsync(INotificationService notifications, NotificationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await notifications.NotifyAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Best effort by design; the request itself is saved.
        }
    }
}
