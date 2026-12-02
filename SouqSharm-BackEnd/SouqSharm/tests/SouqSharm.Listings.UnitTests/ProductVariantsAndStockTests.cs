using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.UnitTests;

public sealed class ProductVariantsAndStockTests
{
    [Fact]
    public void TotalStock_IsTheSumOfTheVariants()
    {
        var product = Data.Pending();
        product.AddVariant("Red", "M", null, 3, Data.Merchant, Data.Now);
        product.AddVariant("Red", "L", null, 4, Data.Merchant, Data.Now);

        Assert.True(product.HasVariants);
        Assert.Equal(7, product.TotalStock);
        Assert.Equal(2, product.StockMovements.Count);
    }

    [Fact]
    public void Variants_NeedAnOption_AndAreUnique()
    {
        var product = Data.Pending();
        product.AddVariant("Red", "M", null, 0, Data.Merchant, Data.Now);

        Assert.Equal(ListingsErrorCodes.Variant.OptionRequired, product.AddVariant(" ", null, null, 0, Data.Merchant, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Variant.Duplicate, product.AddVariant("red", "m", null, 0, Data.Merchant, Data.Now).Error.Code);
    }

    [Fact]
    public void AddingTheFirstVariant_NeedsZeroBaseStock()
    {
        var product = Data.Approved(stock: 2);

        Assert.Equal(ListingsErrorCodes.Variant.BaseStockNotEmpty, product.AddVariant("Blue", null, null, 0, Data.Merchant, Data.Now).Error.Code);
    }

    [Fact]
    public void RemoveVariant_NeedsZeroStock()
    {
        var product = Data.Pending();
        var red = product.AddVariant("Red", null, null, 1, Data.Merchant, Data.Now).Value;

        Assert.Equal(ListingsErrorCodes.Variant.HasStock, product.RemoveVariant(red, Data.Now).Error.Code);
        product.ApplyStock([new StockChange(red, StockChangeMode.Set, 0)], StockSource.Manual, null, Data.Merchant, Data.Now);
        Assert.True(product.RemoveVariant(red, Data.Now).IsSuccess);
    }

    [Fact]
    public void Sku_IsUniqueInsideTheProduct()
    {
        var product = Data.Pending(sku: "TS-1");

        Assert.Equal(ListingsErrorCodes.Sku.Duplicate, product.AddVariant("Red", null, Sku.Create("ts-1").Value, 0, Data.Merchant, Data.Now).Error.Code);
    }

    [Fact]
    public void StockChange_DoesNotTouchTheApproval_AndIsLogged()
    {
        var product = Data.Approved(stock: 5);

        Assert.True(product.ApplyStock([new StockChange(null, StockChangeMode.Add, -2)], StockSource.File, "stock.csv", Data.Merchant, Data.Now).IsSuccess);

        Assert.True(product.IsVisible);
        Assert.Equal(3, product.TotalStock);
        var movement = product.StockMovements[^1];
        Assert.Equal((-2, 3, StockSource.File, "stock.csv"), (movement.Delta, movement.QuantityAfter, movement.Source, movement.Reference));
        Assert.Equal(ApprovalState.Approved, product.Approval.State);
    }

    [Fact]
    public void Stock_NeverGoesNegative_AndAllLinesOrNone()
    {
        var product = Data.Pending();
        var red = product.AddVariant("Red", null, null, 1, Data.Merchant, Data.Now).Value;
        var blue = product.AddVariant("Blue", null, null, 5, Data.Merchant, Data.Now).Value;

        var result = product.ApplyStock(
            [new StockChange(blue, StockChangeMode.Add, -1), new StockChange(red, StockChangeMode.Add, -2)],
            StockSource.Order, "SO-1", null, Data.Now);

        Assert.Equal(ListingsErrorCodes.Stock.Insufficient, result.Error.Code);
        Assert.Equal(6, product.TotalStock);
    }

    [Fact]
    public void Stock_LinesMustFitTheProductShape()
    {
        var plain = Data.Pending();
        var sized = Data.Pending();
        sized.AddVariant(null, "XL", null, 0, Data.Merchant, Data.Now);

        Assert.Equal(ListingsErrorCodes.Variant.NotExpected, plain.ApplyStock([new StockChange(Guid.NewGuid(), StockChangeMode.Set, 1)], StockSource.Manual, null, null, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Variant.Required, sized.ApplyStock([new StockChange(null, StockChangeMode.Set, 1)], StockSource.Manual, null, null, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Variant.NotFound, sized.ApplyStock([new StockChange(Guid.NewGuid(), StockChangeMode.Set, 1)], StockSource.Manual, null, null, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Stock.QuantityInvalid, plain.ApplyStock([new StockChange(null, StockChangeMode.Set, -1)], StockSource.Manual, null, null, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Stock.NoLines, plain.ApplyStock([], StockSource.Manual, null, null, Data.Now).Error.Code);
    }

    [Fact]
    public void ArchivedProduct_StillTakesBackCancelledOrders()
    {
        var product = Data.Approved(stock: 1);
        product.ApplyStock([new StockChange(null, StockChangeMode.Add, -1)], StockSource.Order, "SO-9", null, Data.Now);
        product.Archive(Data.Now);

        Assert.True(product.ApplyStock([new StockChange(null, StockChangeMode.Add, 1)], StockSource.OrderCancelled, "SO-9", null, Data.Now).IsSuccess);
        Assert.Equal(1, product.TotalStock);
    }

    [Fact]
    public void Extras_AvailabilityAloneKeepsTheApproval_PriceChangeDoesNot()
    {
        var product = Data.Pending();
        var wrap = product.AddExtra(Data.Ar("تغليف"), Data.Egp(10), Data.Now).Value;
        product.Approve(Data.FullContent(), LanguageCode.Defaults, Data.Staff, Data.Now);

        Assert.True(product.UpdateExtra(wrap, Data.Ar("تغليف"), Data.Egp(10), false, Data.Now).IsSuccess);
        Assert.True(product.IsVisible);

        Assert.True(product.UpdateExtra(wrap, Data.Ar("تغليف"), Data.Egp(15), false, Data.Now).IsSuccess);
        Assert.False(product.IsVisible);
        Assert.True(product.AddExtra(Data.Ar("بدون بصل"), Data.Egp(0), Data.Now).IsSuccess);
    }
}
