using SouqSharm.Listings.Application.Stock;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;

namespace SouqSharm.Listings.UnitTests;

public sealed class StockUseCaseTests
{
    private readonly FakeProducts _products = new();
    private readonly FakeStores _stores = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private UpdateStockHandler Handler() => new(_stores, _products, _unitOfWork, new FakeClock());

    [Fact]
    public async Task Merchant_UpdatesBySku_AndById_InOneCommand()
    {
        _stores.Add(Data.Merchant);
        var shirt = Data.Pending();
        var red = shirt.AddVariant("Red", null, Sku.Create("SHIRT-RED").Value, 0, Data.Merchant, Data.Now).Value;
        var mug = Data.Approved(stock: 1);
        _products.Add(shirt);
        _products.Add(mug);

        var result = await Handler().HandleAsync(
            new UpdateStockCommand(Data.Merchant, null, StockSource.Manual, null,
            [
                new StockLineInput(null, null, "shirt-red", StockChangeMode.Set, 8),
                new StockLineInput(mug.Id.Value, null, null, StockChangeMode.Add, 4),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal((2, 2), (result.Value.Lines, result.Value.ProductsChanged));
        Assert.Equal(8, shirt.AvailableFor(red));
        Assert.Equal(5, mug.TotalStock);
        Assert.Equal(2, _unitOfWork.Locks);
    }

    [Fact]
    public async Task UnknownLine_OrOtherStoresProduct_FailsTheWholeUpdate()
    {
        _stores.Add(Data.Merchant);
        var mine = Data.Approved(stock: 1);
        var other = SouqSharm.Listings.Domain.Products.Product.Create(Guid.NewGuid(), ProductCategoryId.New(), Data.Content(), Data.Egp(5), null, null, Data.Merchant, Data.Now).Value;
        _products.Add(mine);
        _products.Add(other);

        var result = await Handler().HandleAsync(
            new UpdateStockCommand(Data.Merchant, null, StockSource.Manual, null,
            [
                new StockLineInput(mine.Id.Value, null, null, StockChangeMode.Set, 3),
                new StockLineInput(other.Id.Value, null, null, StockChangeMode.Set, 3),
            ]),
            CancellationToken.None);

        Assert.Equal(ListingsErrorCodes.Stock.LineUnknown, result.Error.Code);
        Assert.Equal(1, mine.TotalStock);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task MerchantWithoutStore_IsRefused()
    {
        var result = await Handler().HandleAsync(
            new UpdateStockCommand(Guid.NewGuid(), null, StockSource.Manual, null, [new StockLineInput(null, null, "X", StockChangeMode.Set, 1)]),
            CancellationToken.None);

        Assert.Equal(ListingsErrorCodes.Store.NotLinked, result.Error.Code);
    }

    [Fact]
    public async Task File_IsParsed_AndGoesThroughTheSameCommand()
    {
        _stores.Add(Data.Merchant);
        var mug = Data.Approved(stock: 1, sku: "MUG-1");
        _products.Add(mug);
        var import = new ImportStockFileHandler(Handler());

        var result = await import.HandleAsync(new ImportStockFileCommand(Data.Merchant, "stock.csv", "sku;quantity\r\nmug-1;12\r\n"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(12, mug.TotalStock);
        Assert.Equal((StockSource.File, "stock.csv"), (mug.StockMovements[^1].Source, mug.StockMovements[^1].Reference));
    }

    [Theory]
    [InlineData("sku,quantity\nA,1\nB,x", 3)]
    [InlineData("A,-1", 1)]
    [InlineData("A", 1)]
    public void Csv_ReportsTheBadLine(string content, int line)
    {
        var result = StockCsv.Parse(content, 100);

        Assert.Equal(ListingsErrorCodes.Stock.FileInvalid, result.Error.Code);
        Assert.Equal(line.ToString(System.Globalization.CultureInfo.InvariantCulture), result.Error.Parameters["line"]);
    }

    [Fact]
    public async Task Integration_UsesTheStoreDirectly_AndTheSourceName()
    {
        var mug = Data.Approved(stock: 1, sku: "MUG-1");
        _products.Add(mug);
        var sync = new SyncInventoryHandler([new FakeInventory()], Handler());

        var result = await sync.HandleAsync(new SyncInventoryCommand(Data.StoreId, "erp"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(40, mug.TotalStock);
        Assert.Equal((StockSource.Integration, "erp", (Guid?)null), (mug.StockMovements[^1].Source, mug.StockMovements[^1].Reference, mug.StockMovements[^1].ActorId));
    }

    private sealed class FakeInventory : SouqSharm.Listings.Application.Abstractions.IInventorySource
    {
        public string Name => "erp";

        public Task<IReadOnlyList<SouqSharm.Listings.Application.Abstractions.InventoryLevel>> ReadAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SouqSharm.Listings.Application.Abstractions.InventoryLevel>>([new("MUG-1", 40)]);
    }
}
