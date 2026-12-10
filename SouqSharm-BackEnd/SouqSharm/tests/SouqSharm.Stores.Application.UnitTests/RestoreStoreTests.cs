using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

/// <summary>The plain store restore releases the store's requests on hold, like restore-with-owner (D67).</summary>
public sealed class RestoreStoreTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeNotifications _notifications = new();
    private readonly FakeHolds _holds = new();

    private RestoreStoreHandler Restore() => new(_stores, _unitOfWork, new FakeClock(), [_holds]);

    private Store Suspended()
    {
        var store = Data.Active(Guid.CreateVersion7());
        Assert.True(store.Suspend("fraud", Data.Staff, Data.Now).IsSuccess);
        _stores.Add(store);
        return store;
    }

    [Fact]
    public async Task Restore_ReleasesTheStoreRequests_ThenNotifiesTheOwner()
    {
        var store = Suspended();
        store.ClearDomainEvents();

        var result = await Restore().HandleAsync(new RestoreStoreCommand(store.Id.Value, "cleared", Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(_notifications, _stores, store);

        Assert.True(result.IsSuccess);
        Assert.Equal(StoreStatus.Active, store.Status);
        Assert.Equal([$"release Store {store.Id.Value}"], _holds.Calls);
        Assert.Contains(_notifications.Sent, n => n.TemplateKey == StoresNotifications.StoreRestored);
    }

    [Fact]
    public async Task Restore_OfAStoreNotSuspended_ReleasesNothing()
    {
        var store = Data.Active(Guid.CreateVersion7());
        _stores.Add(store);

        var result = await Restore().HandleAsync(new RestoreStoreCommand(store.Id.Value, null, Data.Staff), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(_holds.Calls);
    }

    [Fact]
    public async Task Restore_ThatFailsToCommit_ReportsTheFailure_AndASecondTryReleasesAgainSafely()
    {
        var store = Suspended();
        _unitOfWork.FailCommit = true;

        var failed = await Restore().HandleAsync(new RestoreStoreCommand(store.Id.Value, null, Data.Staff), CancellationToken.None);

        // The release ran inside the store transaction and rolled back with it; the retry calls it again, and the
        // release only picks what is still on hold (D61/D64), so nothing is released twice.
        Assert.True(failed.IsFailure);
        _stores.Remove(store);
        var rolledBack = Suspended();
        _unitOfWork.FailCommit = false;
        var retried = await Restore().HandleAsync(new RestoreStoreCommand(rolledBack.Id.Value, null, Data.Staff), CancellationToken.None);

        Assert.True(retried.IsSuccess);
        Assert.Equal(2, _holds.Calls.Count);
    }
}
