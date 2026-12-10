using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

/// <summary>Event-driven store notices (ADR-0014): redelivery never repeats, a plain unlink stays silent.</summary>
public sealed class StoreNotificationConsumerTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeNotifications _notifications = new();

    [Fact]
    public async Task Suspended_Redelivered_NotifiesTheOwnerOnce()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        Assert.True(store.Suspend("fraud", Data.Staff, Data.Now).IsSuccess);
        var domainEvent = Assert.Single(store.DomainEvents.OfType<StoreSuspended>());
        var handler = new StoreSuspendedNotificationHandler(_notifications, _stores);

        await handler.HandleAsync(domainEvent, CancellationToken.None);
        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var notice = Assert.Single(_notifications.Sent);
        Assert.Equal((owner, StoresNotifications.StoreSuspended, "fraud"), (notice.RecipientUserId, notice.TemplateKey, notice.Parameters["reason"]));
    }

    [Fact]
    public async Task PlainUnlink_NotifiesNobody_TransferNotifiesThePreviousOwner()
    {
        var previous = Guid.CreateVersion7();
        var store = Data.Draft();
        _stores.Add(store);
        Assert.True(store.LinkOwner(previous, Data.Staff, Data.Now).IsSuccess);
        Assert.True(store.UnlinkOwner(Data.Staff, Data.Now).IsSuccess);
        var unlinked = Assert.Single(store.DomainEvents.OfType<StoreOwnerUnlinked>());
        var handler = new StoreOwnerUnlinkedNotificationHandler(_notifications, _stores);

        await handler.HandleAsync(unlinked, CancellationToken.None);

        Assert.False(unlinked.ReplacedByTransfer);
        Assert.Empty(_notifications.Sent);
    }
}
