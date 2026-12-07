using SouqSharm.Commerce.Domain.Notifications;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Commerce.Application.Orders;

/// <summary>
/// In-app notices for purchase requests: a new request to the store owner, every status change to the customer. Sent
/// inside the request's transaction (the notification engine joins it), so the change and its notice commit together.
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

    private static async Task SendAsync(INotificationService notifications, NotificationRequest request, CancellationToken cancellationToken) =>
        // A failure result (recipient not found) is skipped; exceptions roll the transaction back.
        _ = await notifications.NotifyAsync(request, cancellationToken).ConfigureAwait(false);
}
