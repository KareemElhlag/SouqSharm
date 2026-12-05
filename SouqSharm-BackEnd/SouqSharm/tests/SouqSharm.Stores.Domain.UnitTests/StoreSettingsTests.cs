using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreSettingsTests
{
    private static DirectContact Contact() => DirectContact.Create("+20 122".Replace(" ", string.Empty, StringComparison.Ordinal), "Sharm, Hadaba").Value;

    [Fact]
    public void ChangeCapabilities_ValidatesBits_AndRaisesOnlyOnChange()
    {
        var store = TestData.Active();

        Assert.Equal(StoresErrorCodes.Capabilities.Invalid, store.ChangeCapabilities((StoreCapabilities)512, TestData.Staff, TestData.Now).Error.Code);
        Assert.True(store.ChangeCapabilities(store.Capabilities, TestData.Staff, TestData.Now).IsSuccess);
        Assert.Empty(store.DomainEvents);

        Assert.True(store.ChangeCapabilities(StoreCapabilities.Hotels, TestData.Staff, TestData.Now).IsSuccess);
        Assert.True(store.CanPublish(StoreCapabilities.Hotels));
        Assert.IsType<StoreCapabilitiesChanged>(Assert.Single(store.DomainEvents));
    }

    [Fact]
    public void DirectContact_OnlyWhenTheCategoryAllowsIt()
    {
        var restaurants = TestData.Restaurants();
        var hospitals = TestData.Hospitals();

        Assert.Equal(StoresErrorCodes.Contact.NotAllowed, TestData.Draft(restaurants).SetDirectContact(Contact(), restaurants).Error.Code);

        var hospital = TestData.Draft(hospitals);
        Assert.True(hospital.SetDirectContact(Contact(), hospitals).IsSuccess);
        Assert.Equal("+20122", hospital.DirectContact!.Phone);
        Assert.True(hospital.SetDirectContact(null, hospitals).IsSuccess);
        Assert.Null(hospital.DirectContact);
    }

    [Fact]
    public void DirectContact_WithAnotherCategory_IsAProgrammingError() =>
        Assert.Throws<ArgumentException>(() => TestData.Draft().SetDirectContact(Contact(), TestData.Hospitals()));

    [Fact]
    public void ChangeCategory_DropsAContactTheNewCategoryForbids_ButKeepsCapabilities()
    {
        var hospitals = TestData.Hospitals();
        var store = TestData.Draft(hospitals);
        store.SetDirectContact(Contact(), hospitals);
        var capabilities = store.Capabilities;

        var restaurants = TestData.Restaurants();
        Assert.True(store.ChangeCategory(restaurants, TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(restaurants.Id, store.CategoryId);
        Assert.Null(store.DirectContact);
        Assert.Equal(capabilities, store.Capabilities);
        Assert.IsType<StoreCategoryChanged>(store.DomainEvents.Last());
    }

    [Fact]
    public void ChangeCurrency_IsLockedOnceListingsExist()
    {
        var store = TestData.Active();

        Assert.Equal(StoresErrorCodes.Currency.LockedByListings, store.ChangeCurrency(Currency.USD, hasListings: true, TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(Currency.EGP, store.Currency);

        Assert.True(store.ChangeCurrency(Currency.EGP, hasListings: true, TestData.Staff, TestData.Now).IsSuccess);
        Assert.True(store.ChangeCurrency(Currency.USD, hasListings: false, TestData.Staff, TestData.Now).IsSuccess);
        Assert.Equal(Currency.USD, store.Currency);
        Assert.Equal("USD", Assert.IsType<StoreCurrencyChanged>(Assert.Single(store.DomainEvents)).Currency);
    }

    [Fact]
    public void Location_And360Media_CanBeSetAndCleared()
    {
        var store = TestData.Draft();
        var location = StoreLocation.Create(27.9158, 34.3300, "Naama Bay").Value;

        Assert.True(store.SetLocation(location).IsSuccess);
        Assert.True(store.SetAllows360Media(true).IsSuccess);
        Assert.Equal(location, store.Location);
        Assert.True(store.Allows360Media);

        store.SetLocation(null);
        Assert.Null(store.Location);
    }
}
