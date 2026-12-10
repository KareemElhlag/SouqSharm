using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>
/// In-app notices to the store owner after a team decision. Sent inside the decision's transaction: the notification
/// engine joins it (IJoinsAmbientTransaction), so the decision and its notice are saved together or not at all.
/// A store without an owner gets none; an owner account that no longer exists is skipped.
/// </summary>
internal static class StoreNotices
{
    public static async Task SendAsync(
        INotificationService notifications,
        Store store,
        string templateKey,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken)
    {
        if (store.Owner?.UserId is not { } owner)
        {
            return;
        }

        // A failure result (recipient not found) is not the decision's problem; exceptions roll the transaction back.
        _ = await notifications.NotifyAsync(new NotificationRequest(owner, templateKey, parameters), cancellationToken).ConfigureAwait(false);
    }

    public static Task OwnerLinkedAsync(INotificationService notifications, Store store, CancellationToken cancellationToken) =>
        SendAsync(notifications, store, StoresNotifications.OwnerLinked, new Dictionary<string, string> { ["number"] = store.Number.Value }, cancellationToken);

    /// <summary>To the merchant who owned the store before a transfer (the store no longer names them).</summary>
    public static async Task OwnerRemovedAsync(INotificationService notifications, Guid previousOwner, Store store, CancellationToken cancellationToken)
    {
        _ = await notifications.NotifyAsync(
            new NotificationRequest(previousOwner, StoresNotifications.OwnerRemoved, new Dictionary<string, string> { ["number"] = store.Number.Value }),
            cancellationToken).ConfigureAwait(false);
    }

    public static Task SuspendedAsync(INotificationService notifications, Store store, string? reason, CancellationToken cancellationToken) =>
        SendAsync(
            notifications,
            store,
            StoresNotifications.StoreSuspended,
            new Dictionary<string, string> { ["number"] = store.Number.Value, ["reason"] = reason?.Trim() ?? string.Empty },
            cancellationToken);

    public static Task RestoredAsync(INotificationService notifications, Store store, CancellationToken cancellationToken) =>
        SendAsync(notifications, store, StoresNotifications.StoreRestored, new Dictionary<string, string> { ["number"] = store.Number.Value }, cancellationToken);

    public static string RoleOf(Store store, Guid mediaId) =>
        store.Media.FirstOrDefault(m => m.Id == mediaId)?.Role.ToString().ToLowerInvariant() ?? string.Empty;
}
