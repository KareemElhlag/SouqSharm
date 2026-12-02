using SouqSharm.SharedKernel.Domain;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreMediaTests
{
    private static MediaItem Item(string key, MediaKind kind = MediaKind.Image) => MediaItem.Create(key, kind, 0).Value;

    [Fact]
    public void Panorama360_NeedsTheStoreFlag()
    {
        var store = TestData.Draft();

        Assert.Equal(StoresErrorCodes.Media.Panorama360NotAllowed, store.AddMedia(Item("s/360.jpg", MediaKind.Panorama360), StoreMediaRole.Gallery, TestData.Now).Error.Code);
        store.SetAllows360Media(true);
        Assert.True(store.AddMedia(Item("s/360.jpg", MediaKind.Panorama360), StoreMediaRole.Gallery, TestData.Now).IsSuccess);
    }

    [Fact]
    public void Turning360Off_HidesThePanoramas_WithoutDeletingThem()
    {
        var store = TestData.Draft();
        store.SetAllows360Media(true);
        store.AddMedia(Item("s/360.jpg", MediaKind.Panorama360), StoreMediaRole.Gallery, TestData.Now);
        store.AddMedia(Item("s/1.jpg"), StoreMediaRole.Gallery, TestData.Now);

        store.SetAllows360Media(false);

        Assert.Equal(2, store.Media.Count);
        Assert.Equal("s/1.jpg", Assert.Single(store.VisibleMedia).Item.FileKey);
    }

    [Fact]
    public void NewLogo_ReplacesTheOldOne()
    {
        var store = TestData.Draft();
        store.AddMedia(Item("s/logo1.png"), StoreMediaRole.Logo, TestData.Now);
        store.AddMedia(Item("s/logo2.png"), StoreMediaRole.Logo, TestData.Now);

        Assert.Equal("s/logo2.png", Assert.Single(store.Media).Item.FileKey);
        Assert.Equal(StoresErrorCodes.Media.NotFound, store.RemoveMedia("s/logo1.png").Error.Code);
        Assert.True(store.RemoveMedia("s/logo2.png").IsSuccess);
    }
}
