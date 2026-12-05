using SouqSharm.Stores.Application.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class StoreMediaUseCaseTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task MerchantPhoto_IsPending_UntilTheTeamApprovesIt()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var add = new AddStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var approve = new ApproveStoreMediaHandler(_stores, _unitOfWork, new FakeClock());

        var added = await add.HandleAsync(new AddStoreMediaCommand(owner, "stores/logo.png", "image", "logo", 0), CancellationToken.None);
        var pending = StoreViews.Details(store).Media;
        var approved = await approve.HandleAsync(new ApproveStoreMediaCommand(store.Id.Value, added.Value, Data.Staff), CancellationToken.None);

        Assert.Equal(("Pending", "logo"), (Assert.Single(pending).State, pending[0].Role));
        Assert.True(approved.IsSuccess);
        Assert.Equal("Approved", Assert.Single(StoreViews.Details(store).Media).State);
        Assert.Single(store.VisibleMedia);
    }

    [Fact]
    public async Task EditingAnApprovedPhoto_HidesItUntilReapproved()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var add = new AddStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var approve = new ApproveStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var update = new UpdateStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var id = (await add.HandleAsync(new AddStoreMediaCommand(owner, "stores/1.jpg", "image", "gallery", 0), CancellationToken.None)).Value;
        await approve.HandleAsync(new ApproveStoreMediaCommand(store.Id.Value, id, Data.Staff), CancellationToken.None);

        var updated = await update.HandleAsync(new UpdateStoreMediaCommand(owner, id, "stores/1b.jpg", "image", 1), CancellationToken.None);

        Assert.True(updated.IsSuccess);
        Assert.Empty(store.VisibleMedia);
        Assert.Equal("Pending", Assert.Single(StoreViews.Details(store).Media).State);
    }

    [Fact]
    public async Task Reject_ShowsTheReasonToTheMerchant()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var add = new AddStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var reject = new RejectStoreMediaHandler(_stores, _unitOfWork, new FakeClock());
        var id = (await add.HandleAsync(new AddStoreMediaCommand(owner, "stores/1.jpg", "image", "gallery", 0), CancellationToken.None)).Value;

        var rejected = await reject.HandleAsync(new RejectStoreMediaCommand(store.Id.Value, id, "صورة غير واضحة", Data.Staff), CancellationToken.None);

        Assert.True(rejected.IsSuccess);
        var entry = Assert.Single(StoreViews.Details(store).Media);
        Assert.Equal(("Rejected", "صورة غير واضحة"), (entry.State, entry.RejectionReason));
    }
}
