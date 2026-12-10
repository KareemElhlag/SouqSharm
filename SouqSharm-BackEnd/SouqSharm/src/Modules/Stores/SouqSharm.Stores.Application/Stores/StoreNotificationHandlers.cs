using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>
/// The store notices as domain-event consumers (ADR-0014): each event that used to notify explicitly in its
/// command handler now notifies here, after commit, through the transactional outbox. Same recipient, template
/// and parameters as the explicit calls; the owner and store number are read from the store at dispatch time,
/// a store without an owner (or gone) gets none. Redelivery never repeats a notice (NotifyOnceAsync).
/// </summary>
internal abstract class StoreOwnerNotificationHandler<TEvent>(
    INotificationService notifications,
    IStoreRepository stores) : DomainEventNotificationHandler<TEvent>(notifications)
    where TEvent : SouqSharm.SharedKernel.Domain.IDomainEvent
{
    /// <summary>Notifies the store's current owner; no store or no owner = no notice.</summary>
    protected async Task NotifyOwnerAsync(
        TEvent domainEvent,
        StoreId storeId,
        string templateKey,
        Func<Store, Dictionary<string, string>> parameters,
        CancellationToken cancellationToken)
    {
        var store = await stores.GetByIdAsync(storeId, cancellationToken).ConfigureAwait(false);
        if (store?.Owner?.UserId is { } owner)
        {
            await NotifyOnceAsync(
                domainEvent,
                new NotificationRequest(owner, templateKey, parameters(store)),
                cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Notifies a named user about a store (the linked/previous owner, who may no longer own it).</summary>
    protected async Task NotifyUserAsync(
        TEvent domainEvent,
        StoreId storeId,
        Guid userId,
        string templateKey,
        CancellationToken cancellationToken)
    {
        var store = await stores.GetByIdAsync(storeId, cancellationToken).ConfigureAwait(false);
        if (store is not null)
        {
            await NotifyOnceAsync(
                domainEvent,
                new NotificationRequest(userId, templateKey, new Dictionary<string, string> { ["number"] = store.Number.Value }),
                cancellationToken).ConfigureAwait(false);
        }
    }

    protected static string RoleOf(Store store, Guid mediaId) =>
        store.Media.FirstOrDefault(m => m.Id == mediaId)?.Role.ToString().ToLowerInvariant() ?? string.Empty;
}

internal sealed class StoreOwnerLinkedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreOwnerLinked>(notifications, stores)
{
    public override Task HandleAsync(StoreOwnerLinked domainEvent, CancellationToken cancellationToken) =>
        NotifyUserAsync(domainEvent, domainEvent.StoreId, domainEvent.UserId, StoresNotifications.OwnerLinked, cancellationToken);
}

/// <summary>Only a transfer notifies the previous owner; a plain unlink stays silent, as before.</summary>
internal sealed class StoreOwnerUnlinkedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreOwnerUnlinked>(notifications, stores)
{
    public override Task HandleAsync(StoreOwnerUnlinked domainEvent, CancellationToken cancellationToken) =>
        domainEvent.ReplacedByTransfer
            ? NotifyUserAsync(domainEvent, domainEvent.StoreId, domainEvent.UserId, StoresNotifications.OwnerRemoved, cancellationToken)
            : Task.CompletedTask;
}

internal sealed class StoreSuspendedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreSuspended>(notifications, stores)
{
    public override Task HandleAsync(StoreSuspended domainEvent, CancellationToken cancellationToken) =>
        NotifyOwnerAsync(
            domainEvent,
            domainEvent.StoreId,
            StoresNotifications.StoreSuspended,
            store => new Dictionary<string, string> { ["number"] = store.Number.Value, ["reason"] = domainEvent.Reason },
            cancellationToken);
}

internal sealed class StoreRestoredNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreRestored>(notifications, stores)
{
    public override Task HandleAsync(StoreRestored domainEvent, CancellationToken cancellationToken) =>
        NotifyOwnerAsync(
            domainEvent,
            domainEvent.StoreId,
            StoresNotifications.StoreRestored,
            store => new Dictionary<string, string> { ["number"] = store.Number.Value },
            cancellationToken);
}

internal sealed class StoreProfileEditApprovedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreProfileEditApproved>(notifications, stores)
{
    public override Task HandleAsync(StoreProfileEditApproved domainEvent, CancellationToken cancellationToken) =>
        NotifyOwnerAsync(
            domainEvent,
            domainEvent.StoreId,
            StoresNotifications.ProfileApproved,
            store => new Dictionary<string, string> { ["number"] = store.Number.Value },
            cancellationToken);
}

internal sealed class StoreProfileEditRejectedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreProfileEditRejected>(notifications, stores)
{
    public override Task HandleAsync(StoreProfileEditRejected domainEvent, CancellationToken cancellationToken) =>
        NotifyOwnerAsync(
            domainEvent,
            domainEvent.StoreId,
            StoresNotifications.ProfileRejected,
            store => new Dictionary<string, string> { ["number"] = store.Number.Value, ["reason"] = domainEvent.Reason },
            cancellationToken);
}

internal sealed class StoreMediaApprovedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreMediaApproved>(notifications, stores)
{
    public override Task HandleAsync(StoreMediaApproved domainEvent, CancellationToken cancellationToken) =>
        NotifyOwnerAsync(
            domainEvent,
            domainEvent.StoreId,
            StoresNotifications.MediaApproved,
            store => new Dictionary<string, string>
            {
                ["number"] = store.Number.Value,
                ["role"] = RoleOf(store, domainEvent.MediaId),
            },
            cancellationToken);
}

internal sealed class StoreMediaRejectedNotificationHandler(INotificationService notifications, IStoreRepository stores)
    : StoreOwnerNotificationHandler<StoreMediaRejected>(notifications, stores)
{
    public override Task HandleAsync(StoreMediaRejected domainEvent, CancellationToken cancellationToken) =>
        NotifyOwnerAsync(
            domainEvent,
            domainEvent.StoreId,
            StoresNotifications.MediaRejected,
            store => new Dictionary<string, string>
            {
                ["number"] = store.Number.Value,
                ["role"] = RoleOf(store, domainEvent.MediaId),
                ["reason"] = domainEvent.Reason,
            },
            cancellationToken);
}
