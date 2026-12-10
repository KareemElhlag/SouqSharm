using SouqSharm.Listings.Application.Catalog;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Products;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Notifications;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.UnitTests;

public sealed class ProductUseCaseTests
{
    private readonly FakeProducts _products = new();
    private readonly FakeCategories _categories = new();
    private readonly FakeStores _stores = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private CreateProductHandler Create() => new(_stores, _products, _categories, _unitOfWork, new FakeClock(), SupportedLanguages.Default);

    private CreateProductCommand Command(Guid categoryId, decimal price = 250, int stock = 4) =>
        new(Data.Merchant, categoryId, "ar", "تيشيرت", "قطن", ["مقاس واسع"], price, "4006381333931", "TS-1", stock);

    [Fact]
    public async Task CreateProduct_InTheStoreCurrency_PendingWithInitialStock()
    {
        _stores.Add(Data.Merchant);
        var category = Data.Category();
        _categories.Add(category);

        var result = await Create().HandleAsync(Command(category.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var product = Assert.Single(_products.Items);
        Assert.Equal(("EGP", 250m, 4), (product.Price.Currency.Code, product.Price.Amount, product.TotalStock));
        Assert.Equal(Data.StoreId, product.StoreId);
        Assert.False(product.IsVisible);
    }

    [Fact]
    public async Task CreateProduct_NeedsAStoreThatCanSellProducts()
    {
        _stores.Add(Data.Merchant, canSell: false);
        var category = Data.Category();
        _categories.Add(category);

        var result = await Create().HandleAsync(Command(category.Id.Value), CancellationToken.None);

        Assert.Equal(ListingsErrorCodes.Capability.NotAllowed, result.Error.Code);
    }

    [Fact]
    public async Task CreateProduct_CollectsFieldErrorsTogether()
    {
        _stores.Add(Data.Merchant);
        var category = Data.Category();
        _categories.Add(category);

        var result = await Create().HandleAsync(
            new CreateProductCommand(Data.Merchant, category.Id.Value, "ar", "تيشيرت", null, null, 10.123m, "123", null, 0),
            CancellationToken.None);

        var errors = Assert.IsType<SouqSharm.SharedKernel.Results.ValidationError>(result.Error).Errors;
        Assert.Contains(errors, e => e.Field == "price");
        Assert.Contains(errors, e => e.Field == "barcode");
    }

    [Fact]
    public async Task CreateProduct_RefusesALanguageTheSettingsDoNotOffer_AndAcceptsAConfiguredOne()
    {
        _stores.Add(Data.Merchant);
        var category = Data.Category();
        _categories.Add(category);
        var withGerman = new CreateProductHandler(_stores, _products, _categories, _unitOfWork, new FakeClock(), SupportedLanguages.From(["ar", "en", "ru", "de"]));

        var refused = await Create().HandleAsync(Command(category.Id.Value) with { SourceLanguage = "de" }, CancellationToken.None);
        var accepted = await withGerman.HandleAsync(Command(category.Id.Value) with { SourceLanguage = "de" }, CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.True(accepted.IsSuccess);
        Assert.Single(_products.Items);
    }

    [Fact]
    public async Task OtherStoresProduct_LooksNotFound()
    {
        _stores.Add(Data.Merchant);
        var foreign = Product.Create(Guid.NewGuid(), ProductCategoryId.New(), Data.Content(), Data.Egp(5), null, null, Guid.NewGuid(), Data.Now).Value;
        _products.Add(foreign);
        var handler = new ArchiveProductHandler(_stores, _products, _unitOfWork, new FakeClock());

        var result = await handler.HandleAsync(new ArchiveProductCommand(Data.Merchant, foreign.Id.Value), CancellationToken.None);

        Assert.Equal(ListingsErrorCodes.Product.NotFound, result.Error.Code);
        Assert.False(foreign.IsArchived);
    }

    [Fact]
    public async Task Approve_WithAnOldVersion_IsRefused()
    {
        var product = Data.Pending();
        _products.Add(product);
        var handler = new ApproveProductHandler(_products, _unitOfWork, new FakeClock(), SupportedLanguages.Default);
        var names = new Dictionary<string, string> { ["ar"] = "تيشيرت", ["en"] = "T-shirt", ["ru"] = "Футболка" };

        var stale = await handler.HandleAsync(new ApproveProductCommand(product.Id.Value, product.Version + 1, names, null, null, Data.Staff), CancellationToken.None);
        var approved = await handler.HandleAsync(new ApproveProductCommand(product.Id.Value, product.Version, names, null, null, Data.Staff), CancellationToken.None);

        Assert.Equal(ListingsErrorCodes.Product.StaleVersion, stale.Error.Code);
        Assert.Equal(ListingsErrorCodes.Product.TranslationMissing, approved.Error.Code);
    }

    [Fact]
    public async Task Catalog_QuotesEachLine_WithItsBlock()
    {
        _stores.Add(Data.Merchant);
        var visible = Data.Approved(stock: 2);
        var hidden = Data.Pending();
        _products.Add(visible);
        _products.Add(hidden);
        var catalog = new ListingCatalog(_products, _stores, new OfferPricing(new FakeOffers()), new FakeClock());

        var quotes = await catalog.QuoteAsync(
            [
                new PurchaseLineRequest(visible.Id.Value, null, [], 2),
                new PurchaseLineRequest(visible.Id.Value, null, [], 3),
                new PurchaseLineRequest(hidden.Id.Value, null, [], 1),
                new PurchaseLineRequest(Guid.NewGuid(), null, [], 1),
                new PurchaseLineRequest(visible.Id.Value, null, [Guid.NewGuid()], 1),
            ],
            TestContext.Current.CancellationToken);

        Assert.Equal(
            new PurchaseBlock?[] { null, PurchaseBlock.OutOfStock, PurchaseBlock.NotVisible, PurchaseBlock.NotFound, PurchaseBlock.ExtraUnavailable },
            quotes.Select(q => q.Block));
        Assert.Equal(100m, quotes[0].Price!.Unit.Amount);
        Assert.True(quotes[0].CanBuy(2));
    }

    [Fact]
    public async Task Reservations_TakeAndGiveBackStock_AllOrNone()
    {
        var a = Data.Approved(stock: 1);
        var b = Data.Approved(stock: 5);
        _products.Add(a);
        _products.Add(b);
        var reservations = new StockReservations(_products, _unitOfWork, new FakeClock());

        var tooMuch = await reservations.ReserveAsync([new(b.Id.Value, null, 1), new(a.Id.Value, null, 2)], "SO-1", TestContext.Current.CancellationToken);
        var taken = await reservations.ReserveAsync([new(a.Id.Value, null, 1)], "SO-2", TestContext.Current.CancellationToken);
        var released = await reservations.ReleaseAsync([new(a.Id.Value, null, 1)], "SO-2", TestContext.Current.CancellationToken);

        Assert.Equal(ListingsErrorCodes.Stock.Insufficient, tooMuch.Error.Code);
        Assert.True(taken.IsSuccess);
        Assert.True(released.IsSuccess);
        Assert.Equal(1, a.TotalStock);
        Assert.Equal(StockSource.OrderCancelled, a.StockMovements[^1].Source);
    }

    [Fact]
    public async Task Reject_NotifiesTheStoreOwner_WithTheReason()
    {
        _stores.Add(Data.Merchant);
        var product = Data.Pending();
        _products.Add(product);
        var notifications = new FakeNotifications();
        var handler = new RejectProductHandler(_products, _unitOfWork, new FakeClock());
        product.ClearDomainEvents();

        var rejected = await handler.HandleAsync(new RejectProductCommand(product.Id.Value, product.Version, "Photo missing", Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(notifications, _stores, _products, new FakeOffers(), product);

        Assert.True(rejected.IsSuccess);
        var sent = Assert.Single(notifications.Sent);
        Assert.Equal((Data.Merchant, ListingsNotifications.ProductRejected, "Photo missing"), (sent.RecipientUserId, sent.TemplateKey, sent.Parameters["reason"]));
        Assert.False(string.IsNullOrEmpty(sent.Parameters["name"]));
    }

    [Fact]
    public async Task Reject_WithAStaleVersion_SendsNothing()
    {
        _stores.Add(Data.Merchant);
        var product = Data.Pending();
        _products.Add(product);
        var notifications = new FakeNotifications();
        var handler = new RejectProductHandler(_products, _unitOfWork, new FakeClock());
        product.ClearDomainEvents();

        var stale = await handler.HandleAsync(new RejectProductCommand(product.Id.Value, product.Version + 1, "Photo missing", Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(notifications, _stores, _products, new FakeOffers(), product);

        Assert.True(stale.IsFailure);
        Assert.Empty(notifications.Sent);
    }
}
