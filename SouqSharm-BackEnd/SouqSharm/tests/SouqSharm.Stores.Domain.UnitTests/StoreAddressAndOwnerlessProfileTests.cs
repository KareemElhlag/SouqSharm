using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

/// <summary>v1 close-out: the written address is public only after staff publish it; staff edit an ownerless store's profile.</summary>
public sealed class StoreAddressAndOwnerlessProfileTests
{
    private static StoreLocation At(string? address) => StoreLocation.Create(27.91, 34.33, address).Value;

    [Fact]
    public void Address_StartsHidden_AndApprovalDoesNotPublishIt()
    {
        var store = TestData.Draft();
        Assert.True(store.SetLocation(At("12 Peace Road")).IsSuccess);

        Assert.True(store.ApproveProfileEdit(store.PendingProfileEdit!.Id, TestData.FullProfile(), LanguageCode.Defaults, TestData.Staff, TestData.Now).IsSuccess);

        Assert.False(store.AddressPublished);
    }

    [Fact]
    public void Publish_WithoutAWrittenAddress_IsRefused()
    {
        var store = TestData.Draft();
        Assert.True(store.SetLocation(At(null)).IsSuccess);

        Assert.Equal(StoresErrorCodes.Location.AddressMissing, store.SetAddressPublished(true, TestData.Staff, TestData.Now).Error.Code);
        Assert.False(store.AddressPublished);
    }

    [Fact]
    public void ANewOrRemovedAddress_HidesItAgain_ButMovingThePinDoesNot()
    {
        var store = TestData.Active();
        store.SetLocation(At("12 Peace Road"));
        Assert.True(store.SetAddressPublished(true, TestData.Staff, TestData.Now).IsSuccess);
        Assert.IsType<StoreAddressVisibilityChanged>(store.DomainEvents.Last());

        store.SetLocation(StoreLocation.Create(27.95, 34.36, "12 Peace Road").Value);
        Assert.True(store.AddressPublished);

        store.SetLocation(At("14 Peace Road"));
        Assert.False(store.AddressPublished);

        store.SetAddressPublished(true, TestData.Staff, TestData.Now);
        store.SetLocation(null);
        Assert.False(store.AddressPublished);
    }

    [Fact]
    public void Publish_OnAClosedStore_IsRefused()
    {
        var store = TestData.Draft();
        store.SetLocation(At("12 Peace Road"));
        Assert.True(store.Close("closing", TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(StoresErrorCodes.Store.Closed, store.SetAddressPublished(true, TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void OwnerlessProfile_ApprovesTheWaitingRevision_WithTheStaffTexts()
    {
        var store = TestData.Draft();
        var waiting = store.PendingProfileEdit!.Id;

        Assert.True(store.SetProfileWithoutOwner(TestData.FullProfile("Harbour"), LanguageCode.Defaults, TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(TestData.FullProfile("Harbour"), store.Profile);
        Assert.Null(store.PendingProfileEdit);
        Assert.Single(store.ProfileRevisions, r => r.Id == waiting);
    }

    [Fact]
    public void OwnerlessProfile_AddsARevision_WhenNoneWaits()
    {
        var store = TestData.Draft();
        store.SetProfileWithoutOwner(TestData.FullProfile("First"), LanguageCode.Defaults, TestData.Staff, TestData.Now);

        Assert.True(store.SetProfileWithoutOwner(TestData.FullProfile("Second"), LanguageCode.Defaults, TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(2, store.ProfileRevisions.Count);
        Assert.Equal(TestData.FullProfile("Second"), store.Profile);
    }

    [Fact]
    public void OwnerlessProfile_IsRefused_OnceTheStoreHasAnOwner()
    {
        var store = TestData.Active();

        var error = store.SetProfileWithoutOwner(TestData.FullProfile("Other"), LanguageCode.Defaults, TestData.Staff, TestData.Now).Error;

        Assert.Equal(StoresErrorCodes.Profile.StoreHasOwner, error.Code);
        Assert.Equal(TestData.FullProfile(), store.Profile);
    }
}
