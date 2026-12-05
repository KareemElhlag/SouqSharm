using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreCategoryTests
{
    [Theory]
    [InlineData("restaurant")]
    [InlineData(" Hospital ")]
    [InlineData("car-rental-2")]
    public void Create_AcceptsAndNormalisesValidSlugs(string slug)
    {
        var category = StoreCategory.Create(slug, TestData.Text("x"), false, StoreCapabilities.Products);

        Assert.True(category.IsSuccess);
        Assert.Equal(slug.Trim().ToLowerInvariant(), category.Value.Slug);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("-shop")]
    [InlineData("shop-")]
    [InlineData("مطعم")]
    [InlineData("bad slug")]
    public void Create_RejectsInvalidSlugs(string slug) =>
        Assert.Equal(StoresErrorCodes.Category.SlugInvalid, StoreCategory.Create(slug, TestData.Text("x"), false, StoreCapabilities.None).Error.Code);

    [Fact]
    public void UnknownCapabilityBits_AreRejected()
    {
        Assert.Equal(StoresErrorCodes.Capabilities.Invalid, StoreCategory.Create("shop", TestData.Text("x"), false, (StoreCapabilities)128).Error.Code);

        var category = TestData.Restaurants();
        Assert.True(category.SetDefaultCapabilities((StoreCapabilities)256).IsFailure);
        Assert.Equal(StoreCapabilities.Restaurants | StoreCapabilities.Products, category.DefaultCapabilities);
    }

    [Fact]
    public void DirectContactFlag_AndDefaults_CanBeChangedByTheTeam()
    {
        var category = TestData.Restaurants();

        category.SetAllowsDirectContact(true);
        Assert.True(category.SetDefaultCapabilities(StoreCapabilities.Services).IsSuccess);

        Assert.True(category.AllowsDirectContact);
        Assert.Equal(StoreCapabilities.Services, category.DefaultCapabilities);
    }

    [Fact]
    public void Capabilities_Allows_NeedsEveryRequestedFlag()
    {
        var held = StoreCapabilities.Products | StoreCapabilities.Services;

        Assert.True(held.Allows(StoreCapabilities.Products));
        Assert.True(held.Allows(StoreCapabilities.Products | StoreCapabilities.Services));
        Assert.False(held.Allows(StoreCapabilities.Products | StoreCapabilities.Hotels));
        Assert.False(held.Allows(StoreCapabilities.None));
    }
}
