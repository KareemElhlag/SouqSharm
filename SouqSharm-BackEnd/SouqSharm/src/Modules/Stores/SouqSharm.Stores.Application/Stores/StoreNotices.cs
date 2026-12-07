using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>
/// In-app notices to the store owner after a team decision. Best effort, like the booking notices: a failure never
/// undoes the decision, which is already saved. A store without an owner gets none.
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

        try
        {
            await notifications.NotifyAsync(new NotificationRequest(owner, templateKey, parameters), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Best effort by design; the decision itself is saved.
        }
    }

    public static Task OwnerLinkedAsync(INotificationService notifications, Store store, CancellationToken cancellationToken) =>
        SendAsync(notifications, store, StoresNotifications.OwnerLinked, new Dictionary<string, string> { ["number"] = store.Number.Value }, cancellationToken);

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
