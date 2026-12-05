using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.UnitTests;

public sealed class ProductApprovalTests
{
    [Fact]
    public void NewProduct_IsPending_AndHidden()
    {
        var product = Data.Pending();

        Assert.Equal(ApprovalState.Pending, product.Approval.State);
        Assert.False(product.IsVisible);
        Assert.Contains(product.DomainEvents, e => e is ProductSubmittedForReview);
    }

    [Fact]
    public void Create_NeedsAPositivePrice()
    {
        var zero = Product.Create(Data.StoreId, ProductCategoryId.New(), Data.Content(), Data.Egp(0), null, null, Data.Merchant, Data.Now);

        Assert.Equal(ListingsErrorCodes.Product.PriceInvalid, zero.Error.Code);
    }

    [Fact]
    public void Approve_NeedsEveryLanguage_ThenShowsTheProduct()
    {
        var product = Data.Pending();

        Assert.Equal(ListingsErrorCodes.Product.TranslationMissing, product.Approve(Data.Content(), LanguageCode.Defaults, Data.Staff, Data.Now).Error.Code);
        Assert.True(product.Approve(Data.FullContent(), LanguageCode.Defaults, Data.Staff, Data.Now).IsSuccess);

        Assert.True(product.IsVisible);
        Assert.Equal(Data.FullContent(), product.Content);
    }

    [Theory]
    [InlineData("price")]
    [InlineData("details")]
    [InlineData("variant")]
    [InlineData("extra")]
    [InlineData("media")]
    public void AnyContentChange_OnAnApprovedProduct_SendsItBackToPending(string change)
    {
        var product = Data.Approved(stock: 0);

        var result = change switch
        {
            "price" => product.UpdateDetails(product.CategoryId, product.Content, Data.Egp(90), null, null, Data.Now),
            "details" => product.UpdateDetails(product.CategoryId, Data.Content("قميص"), product.Price, null, null, Data.Now),
            "variant" => product.AddVariant("Red", "M", null, 0, Data.Merchant, Data.Now),
            "extra" => product.AddExtra(Data.Ar("تغليف هدية"), Data.Egp(10), Data.Now),
            _ => product.AddMedia(MediaItem.Create("products/1.jpg", MediaKind.Image, 0).Value, false, Data.Now),
        };

        Assert.True(result.IsSuccess);
        Assert.Equal(ApprovalState.Pending, product.Approval.State);
        Assert.False(product.IsVisible);
    }

    [Fact]
    public void SameDetailsAgain_DoesNotSendItBack()
    {
        var product = Data.Approved();

        Assert.True(product.UpdateDetails(product.CategoryId, product.Content, product.Price, product.Barcode, product.Sku, Data.Now).IsSuccess);
        Assert.True(product.IsVisible);
    }

    [Fact]
    public void Reject_NeedsAReason()
    {
        var product = Data.Pending();

        Assert.Equal(SharedKernelErrorCodes.Approval.ReasonRequired, product.Reject(Data.Staff, " ", Data.Now).Error.Code);
        Assert.True(product.Reject(Data.Staff, "blurry photos", Data.Now).IsSuccess);
        Assert.Equal(ApprovalState.Rejected, product.Approval.State);
        Assert.Equal(SharedKernelErrorCodes.Approval.NotPending, product.Approve(Data.FullContent(), LanguageCode.Defaults, Data.Staff, Data.Now).Error.Code);
    }

    [Fact]
    public void Archived_RefusesEveryChange()
    {
        var product = Data.Approved();
        Assert.True(product.Archive(Data.Now).IsSuccess);

        Assert.False(product.IsVisible);
        Assert.Equal(ListingsErrorCodes.Product.Archived, product.UpdateDetails(product.CategoryId, product.Content, Data.Egp(5), null, null, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Product.Archived, product.Archive(Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Product.Archived, product.ApplyStock([new StockChange(null, StockChangeMode.Set, 1)], StockSource.Manual, null, null, Data.Now).Error.Code);
    }

    [Fact]
    public void PriceInAnotherCurrency_IsRefused()
    {
        var product = Data.Approved();
        var usd = SouqSharm.SharedKernel.Primitives.Money.Create(5, SouqSharm.SharedKernel.Primitives.Currency.USD).Value;

        Assert.Equal(ListingsErrorCodes.Product.CurrencyMismatch, product.UpdateDetails(product.CategoryId, product.Content, usd, null, null, Data.Now).Error.Code);
    }

    [Fact]
    public void Media_360NeedsTheStoreFlag()
    {
        var product = Data.Pending();
        var panorama = MediaItem.Create("products/p.jpg", MediaKind.Panorama360, 0).Value;

        Assert.Equal(ListingsErrorCodes.Media.Panorama360NotAllowed, product.AddMedia(panorama, false, Data.Now).Error.Code);
        Assert.True(product.AddMedia(panorama, true, Data.Now).IsSuccess);
        Assert.Equal(ListingsErrorCodes.Media.NotFound, product.RemoveMedia("nope", Data.Now).Error.Code);
    }
}
