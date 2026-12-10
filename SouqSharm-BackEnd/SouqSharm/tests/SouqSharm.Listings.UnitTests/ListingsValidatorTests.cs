using FluentValidation.Results;
using SouqSharm.Listings.Application.Categories;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Products;
using SouqSharm.Listings.Application.Stock;
using SouqSharm.Listings.Application.Validation;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.UnitTests;

public sealed class ListingsValidatorTests
{
    private static readonly ISupportedLanguages Languages = SupportedLanguages.Default;
    private static readonly DateTimeOffset Starts = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    private static Dictionary<string, string> Names(string text = "Tea") => new() { ["en"] = text };

    [Fact]
    public void Category_ChecksSlugAndNames()
    {
        var validator = new CreateProductCategoryCommandValidator(Languages);
        Assert.Contains(ListingsErrorCodes.Category.SlugInvalid,
            Codes(validator.Validate(new CreateProductCategoryCommand("Bad Slug!", Names(), null))));
        Assert.True(validator.Validate(new CreateProductCategoryCommand("drinks", Names(), null)).IsValid);
        Assert.Contains(SharedKernelErrorCodes.LocalizedText.Empty,
            Codes(new UpdateProductCategoryCommandValidator(Languages).Validate(new UpdateProductCategoryCommand(Guid.NewGuid(), new Dictionary<string, string>(), true))));
    }

    [Fact]
    public void CreateAndUpdateProduct_CheckTextsPriceCodesAndStock()
    {
        var create = new CreateProductCommandValidator(Languages);
        var invalid = create.Validate(new CreateProductCommand(Guid.NewGuid(), Guid.NewGuid(), "xx", "", new string('x', 5001),
            [new string('x', 201)], 0, "123", "bad sku!", -1));
        Assert.Contains(ListingsErrorCodes.Product.LanguageUnsupported, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Product.NameInvalid, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Product.DescriptionTooLong, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Product.FeatureInvalid, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Product.PriceInvalid, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Barcode.Invalid, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Sku.Invalid, Codes(invalid));
        Assert.Contains(ListingsErrorCodes.Stock.QuantityInvalid, Codes(invalid));
        Assert.True(create.Validate(new CreateProductCommand(Guid.NewGuid(), Guid.NewGuid(), "en", "Tea", null, ["fresh"], 50, null, "TEA-1", 10)).IsValid);
        Assert.Contains(ListingsErrorCodes.Product.PriceInvalid,
            Codes(new UpdateProductCommandValidator().Validate(new UpdateProductCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Tea", null, null, -1, null, null))));
    }

    [Fact]
    public void VariantsAndExtras_CheckOptionsNamesAndPrices()
    {
        var add = new AddVariantCommandValidator();
        Assert.Contains(ListingsErrorCodes.Variant.OptionRequired,
            Codes(add.Validate(new AddVariantCommand(Guid.NewGuid(), Guid.NewGuid(), null, " ", null, 0))));
        Assert.Contains(ListingsErrorCodes.Stock.QuantityInvalid,
            Codes(add.Validate(new AddVariantCommand(Guid.NewGuid(), Guid.NewGuid(), "red", null, null, -1))));
        Assert.True(add.Validate(new AddVariantCommand(Guid.NewGuid(), Guid.NewGuid(), "red", "L", "TEA-RED", 5)).IsValid);
        Assert.Contains(ListingsErrorCodes.Sku.Invalid,
            Codes(new UpdateVariantCommandValidator().Validate(new UpdateVariantCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "red", null, "bad sku!"))));
        Assert.Contains(ListingsErrorCodes.Extra.NameInvalid,
            Codes(new AddExtraCommandValidator().Validate(new AddExtraCommand(Guid.NewGuid(), Guid.NewGuid(), "", 5))));
        Assert.Contains(ListingsErrorCodes.Extra.PriceInvalid,
            Codes(new UpdateExtraCommandValidator().Validate(new UpdateExtraCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Gift wrap", -1, true))));
    }

    [Fact]
    public void MediaApprovalAndLists_CheckShape()
    {
        Assert.Contains(SharedKernelErrorCodes.Media.KeyInvalid,
            Codes(new AddProductMediaCommandValidator().Validate(new AddProductMediaCommand(Guid.NewGuid(), Guid.NewGuid(), "", null, -1))));
        var approve = new ApproveProductCommandValidator(Languages);
        Assert.Contains(ListingsErrorCodes.Product.NameInvalid,
            Codes(approve.Validate(new ApproveProductCommand(Guid.NewGuid(), 1,
                new Dictionary<string, string> { ["en"] = new string('x', 201) }, null, null, Guid.NewGuid()))));
        Assert.True(approve.Validate(new ApproveProductCommand(Guid.NewGuid(), 1, Names(), null, [Names("fresh")], Guid.NewGuid())).IsValid);
        Assert.Contains(SharedKernelErrorCodes.Approval.ReasonRequired,
            Codes(new RejectProductCommandValidator().Validate(new RejectProductCommand(Guid.NewGuid(), 1, "", Guid.NewGuid()))));
        Assert.Contains(SharedKernelErrorCodes.Validation.Invalid,
            Codes(new ListAllProductsQueryValidator().Validate(new ListAllProductsQuery("gone", null, null, null))));
        Assert.True(new ListAllProductsQueryValidator().Validate(new ListAllProductsQuery("Archived", null, null, null)).IsValid);
        Assert.Contains(SharedKernelErrorCodes.Validation.Invalid,
            Codes(new ListAllOffersQueryValidator().Validate(new ListAllOffersQuery("gone", null, null))));
    }

    [Fact]
    public void Offers_CheckKindValueAndPeriod()
    {
        var create = new CreateOfferCommandValidator();
        Assert.Contains(ListingsErrorCodes.Offer.ValueInvalid,
            Codes(create.Validate(new CreateOfferCommand(Guid.NewGuid(), Guid.NewGuid(), "PERCENT", 100, Starts, Starts.AddDays(1)))));
        Assert.Contains(ListingsErrorCodes.Offer.PeriodInvalid,
            Codes(create.Validate(new CreateOfferCommand(Guid.NewGuid(), Guid.NewGuid(), "FIXED", 10, Starts, Starts))));
        Assert.True(create.Validate(new CreateOfferCommand(Guid.NewGuid(), Guid.NewGuid(), "percent", 10, Starts, Starts.AddDays(1))).IsValid);
        Assert.Contains(ListingsErrorCodes.Offer.ValueInvalid,
            Codes(new ChangeOfferCommandValidator().Validate(new ChangeOfferCommand(Guid.NewGuid(), Guid.NewGuid(), "BOGO", 10, Starts, Starts.AddDays(1)))));
        Assert.Contains(SharedKernelErrorCodes.Approval.ReasonRequired,
            Codes(new RejectOfferCommandValidator().Validate(new RejectOfferCommand(Guid.NewGuid(), 1, "", Guid.NewGuid()))));
    }

    [Fact]
    public void StockCommands_CheckContentSourceAndLines()
    {
        Assert.Contains(ListingsErrorCodes.Stock.NoLines,
            Codes(new ImportStockFileCommandValidator().Validate(new ImportStockFileCommand(Guid.NewGuid(), "stock.csv", ""))));
        Assert.True(new ImportStockFileCommandValidator().Validate(new ImportStockFileCommand(Guid.NewGuid(), "stock.csv", "sku,qty")).IsValid);
        Assert.False(new SyncInventoryCommandValidator().Validate(new SyncInventoryCommand(Guid.NewGuid(), "")).IsValid);
        var update = new UpdateStockCommandValidator();
        Assert.Contains(ListingsErrorCodes.Stock.NoLines,
            Codes(update.Validate(new UpdateStockCommand(Guid.NewGuid(), null, StockSource.Manual, null, []))));
        Assert.Contains(SharedKernelErrorCodes.Validation.Invalid,
            Codes(update.Validate(new UpdateStockCommand(null, null, StockSource.Order, null,
                [new StockLineInput(Guid.NewGuid(), null, null, StockChangeMode.Set, 1)]))));
        Assert.Contains(ListingsErrorCodes.Stock.QuantityInvalid,
            Codes(update.Validate(new UpdateStockCommand(Guid.NewGuid(), null, StockSource.Manual, null,
                [new StockLineInput(Guid.NewGuid(), null, null, StockChangeMode.Set, -1)]))));
        Assert.True(update.Validate(new UpdateStockCommand(Guid.NewGuid(), null, StockSource.Manual, null,
            [new StockLineInput(Guid.NewGuid(), null, null, StockChangeMode.Set, 5)])).IsValid);
    }
}
