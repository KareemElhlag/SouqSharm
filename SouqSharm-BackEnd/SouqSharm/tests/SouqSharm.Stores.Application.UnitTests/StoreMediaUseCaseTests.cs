using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Notifications;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class StoreMediaUseCaseTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeFiles _files = new();
    private readonly FakeNotifications _notifications = new();

    private AddStoreMediaHandler Add() => new(_stores, _unitOfWork, _files, new FakeClock());

    private ApproveStoreMediaHandler Approve() => new(_stores, _unitOfWork, _files, new FakeClock());

    [Fact]
    public async Task MerchantPhoto_IsPending_UntilTheTeamApprovesIt()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var key = _files.Upload(owner, "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png");

        var added = await Add().HandleAsync(new AddStoreMediaCommand(owner, key, "image", "logo", 0), CancellationToken.None);
        var pending = StoreViews.Details(store).Media;
        store.ClearDomainEvents();
        var approved = await Approve().HandleAsync(new ApproveStoreMediaCommand(store.Id.Value, added.Value, Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(_notifications, _stores, store);

        Assert.Equal(("Pending", "logo"), (Assert.Single(pending).State, pending[0].Role));
        Assert.Equal(key, Assert.Single(_files.Claimed));
        Assert.True(approved.IsSuccess);
        Assert.Equal("Approved", Assert.Single(StoreViews.Details(store).Media).State);
        Assert.Single(store.VisibleMedia);
        var notice = Assert.Single(_notifications.Sent);
        Assert.Equal((owner, StoresNotifications.MediaApproved, "logo"), (notice.RecipientUserId, notice.TemplateKey, notice.Parameters["role"]));
    }

    [Fact]
    public async Task SomebodyElsesUpload_CannotBeAttached()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var key = _files.Upload(Guid.CreateVersion7(), "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png");

        var added = await Add().HandleAsync(new AddStoreMediaCommand(owner, key, "image", "gallery", 0), CancellationToken.None);

        Assert.Equal("STG.File.NotOwner", added.Error.Code);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task ApprovingANewLogo_ReleasesTheOldFile()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var oldKey = _files.Upload(owner, "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png");
        var newKey = _files.Upload(owner, "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d5.png");
        var first = (await Add().HandleAsync(new AddStoreMediaCommand(owner, oldKey, "image", "logo", 0), CancellationToken.None)).Value;
        await Approve().HandleAsync(new ApproveStoreMediaCommand(store.Id.Value, first, Data.Staff), CancellationToken.None);

        var second = (await Add().HandleAsync(new AddStoreMediaCommand(owner, newKey, "image", "logo", 0), CancellationToken.None)).Value;
        Assert.Empty(_files.Released);
        await Approve().HandleAsync(new ApproveStoreMediaCommand(store.Id.Value, second, Data.Staff), CancellationToken.None);

        Assert.Equal(oldKey, Assert.Single(_files.Released));
        Assert.Equal(newKey, Assert.Single(store.VisibleMedia).Item.FileKey);
    }

    [Fact]
    public async Task EditingAnApprovedPhoto_HidesItUntilReapproved()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var key = _files.Upload(owner, "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png");
        var newKey = _files.Upload(owner, "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d5.png");
        var update = new UpdateStoreMediaHandler(_stores, _unitOfWork, _files, new FakeClock());
        var id = (await Add().HandleAsync(new AddStoreMediaCommand(owner, key, "image", "gallery", 0), CancellationToken.None)).Value;
        await Approve().HandleAsync(new ApproveStoreMediaCommand(store.Id.Value, id, Data.Staff), CancellationToken.None);

        var updated = await update.HandleAsync(new UpdateStoreMediaCommand(owner, id, newKey, "image", 1), CancellationToken.None);

        Assert.True(updated.IsSuccess);
        Assert.Empty(store.VisibleMedia);
        Assert.Equal(key, Assert.Single(_files.Released));
        Assert.Equal("Pending", Assert.Single(StoreViews.Details(store).Media).State);
    }

    [Fact]
    public async Task Reject_ShowsTheReasonToTheMerchant_AndRemove_ReleasesTheFile()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var key = _files.Upload(owner, "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png");
        var reject = new RejectStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var remove = new RemoveStoreMediaHandler(_stores, _unitOfWork, _files);
        var id = (await Add().HandleAsync(new AddStoreMediaCommand(owner, key, "image", "gallery", 0), CancellationToken.None)).Value;

        var rejected = await reject.HandleAsync(new RejectStoreMediaCommand(store.Id.Value, id, "صورة غير واضحة", Data.Staff), CancellationToken.None);
        var entry = Assert.Single(StoreViews.Details(store, _files.ReadUrls([key])).Media);
        var removed = await remove.HandleAsync(new RemoveStoreMediaCommand(owner, id), CancellationToken.None);

        Assert.True(rejected.IsSuccess);
        Assert.Equal(("Rejected", "صورة غير واضحة", "/files/" + key), (entry.State, entry.RejectionReason, entry.Url));
        Assert.True(removed.IsSuccess);
        Assert.Equal(key, Assert.Single(_files.Released));
    }
}
