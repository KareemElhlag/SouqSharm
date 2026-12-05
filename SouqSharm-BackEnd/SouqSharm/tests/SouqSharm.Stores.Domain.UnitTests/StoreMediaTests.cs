using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreMediaTests
{
    private static MediaItem Item(string key, MediaKind kind = MediaKind.Image, int order = 0) => MediaItem.Create(key, kind, order).Value;

    private static Guid AddApproved(Store store, string key, StoreMediaRole role = StoreMediaRole.Gallery, MediaKind kind = MediaKind.Image)
    {
        var id = store.AddMedia(Item(key, kind), role, TestData.Now).Value;
        store.ApproveMedia(id, TestData.Staff, TestData.Now).ThrowIfFailed();
        return id;
    }

    [Fact]
    public void Panorama360_NeedsTheStoreFlag()
    {
        var store = TestData.Draft();

        Assert.Equal(StoresErrorCodes.Media.Panorama360NotAllowed, store.AddMedia(Item("s/360.jpg", MediaKind.Panorama360), StoreMediaRole.Gallery, TestData.Now).Error.Code);
        store.SetAllows360Media(true);
        Assert.True(store.AddMedia(Item("s/360.jpg", MediaKind.Panorama360), StoreMediaRole.Gallery, TestData.Now).IsSuccess);
    }

    [Fact]
    public void NewPhoto_WaitsForTheTeam_BeforeCustomersSeeIt()
    {
        var store = TestData.Draft();

        var id = store.AddMedia(Item("s/1.jpg"), StoreMediaRole.Gallery, TestData.Now).Value;

        Assert.Empty(store.VisibleMedia);
        Assert.Equal(id, Assert.Single(store.PendingMedia).Id);

        Assert.True(store.ApproveMedia(id, TestData.Staff, TestData.Now).IsSuccess);
        Assert.Equal("s/1.jpg", Assert.Single(store.VisibleMedia).Item.FileKey);
        Assert.Empty(store.PendingMedia);
        Assert.Contains(store.DomainEvents, e => e is StoreMediaApproved approved && approved.MediaId == id);
    }

    [Fact]
    public void Turning360Off_HidesTheApprovedPanoramas_WithoutDeletingThem()
    {
        var store = TestData.Draft();
        store.SetAllows360Media(true);
        AddApproved(store, "s/360.jpg", kind: MediaKind.Panorama360);
        AddApproved(store, "s/1.jpg");

        store.SetAllows360Media(false);

        Assert.Equal(2, store.Media.Count);
        Assert.Equal("s/1.jpg", Assert.Single(store.VisibleMedia).Item.FileKey);
    }

    [Fact]
    public void EditingAnApprovedPhoto_SendsItBackToPending()
    {
        var store = TestData.Draft();
        var id = AddApproved(store, "s/1.jpg");

        Assert.True(store.UpdateMedia(id, Item("s/1-new.jpg", order: 2), TestData.Now.AddHours(1)).IsSuccess);

        var media = Assert.Single(store.Media);
        Assert.Equal(ApprovalState.Pending, media.Approval.State);
        Assert.Equal(("s/1-new.jpg", 2), (media.Item.FileKey, media.Item.SortOrder));
        Assert.Empty(store.VisibleMedia);
    }

    [Fact]
    public void NewLogo_WaitsWhileTheApprovedOneStaysVisible_AndReplacesItOnApproval()
    {
        var store = TestData.Draft();
        AddApproved(store, "s/logo1.png", StoreMediaRole.Logo);

        var waiting = store.AddMedia(Item("s/logo2.png"), StoreMediaRole.Logo, TestData.Now).Value;
        var newest = store.AddMedia(Item("s/logo3.png"), StoreMediaRole.Logo, TestData.Now).Value;

        Assert.Equal("s/logo1.png", Assert.Single(store.VisibleMedia).Item.FileKey);
        Assert.Equal(newest, Assert.Single(store.PendingMedia).Id);
        Assert.Equal(StoresErrorCodes.Media.NotFound, store.ApproveMedia(waiting, TestData.Staff, TestData.Now).Error.Code);

        var old = Assert.Single(store.VisibleMedia).Id;
        store.ApproveMedia(newest, TestData.Staff, TestData.Now).ThrowIfFailed();

        Assert.Equal("s/logo3.png", Assert.Single(store.Media).Item.FileKey);
        Assert.Equal(StoresErrorCodes.Media.NotFound, store.RemoveMedia(old).Error.Code);
        Assert.True(store.RemoveMedia(newest).IsSuccess);
        Assert.Empty(store.Media);
    }

    [Fact]
    public void Reject_NeedsAReason_AndKeepsThePhotoHidden()
    {
        var store = TestData.Draft();
        var id = store.AddMedia(Item("s/1.jpg"), StoreMediaRole.Gallery, TestData.Now).Value;

        Assert.Equal(SharedKernelErrorCodes.Approval.ReasonRequired, store.RejectMedia(id, " ", TestData.Staff, TestData.Now).Error.Code);
        Assert.True(store.RejectMedia(id, "صورة غير واضحة", TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(ApprovalState.Rejected, Assert.Single(store.Media).Approval.State);
        Assert.Empty(store.VisibleMedia);
        Assert.Equal(SharedKernelErrorCodes.Approval.NotPending, store.ApproveMedia(id, TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void ApprovingAnUnknownPhoto_IsNotFound()
    {
        var store = TestData.Draft();

        Assert.Equal(StoresErrorCodes.Media.NotFound, store.ApproveMedia(Guid.NewGuid(), TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void SearchText_HasTheNumber_AndTheApprovedNamesInEveryLanguage()
    {
        var store = TestData.Active();

        Assert.StartsWith(store.Number.Value.ToLowerInvariant(), store.SearchText, StringComparison.Ordinal);
        foreach (var name in store.Profile!.Name.Values.Values)
        {
            Assert.Contains(name.ToLowerInvariant(), store.SearchText, StringComparison.Ordinal);
        }
    }
}
