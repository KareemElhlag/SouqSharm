using SouqSharm.Listings.Application.Catalog;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.UnitTests;

public sealed class OfferTests
{
    private static readonly DateTimeOffset Start = Data.Now.AddDays(-1);
    private static readonly DateTimeOffset End = Data.Now.AddDays(7);

    private static ProductOffer Approved(Product product, OfferKind kind, decimal value)
    {
        var offer = ProductOffer.Create(product, kind, value, Start, End, Data.Merchant, Data.Now).Value;
        offer.Approve(Data.Staff, Data.Now);
        return offer;
    }

    [Theory]
    [InlineData(OfferKind.Percent, 0, ListingsErrorCodes.Offer.ValueInvalid)]
    [InlineData(OfferKind.Percent, 100, ListingsErrorCodes.Offer.ValueInvalid)]
    [InlineData(OfferKind.Fixed, 100, ListingsErrorCodes.Offer.FixedTooHigh)]
    [InlineData(OfferKind.Fixed, 0.001, ListingsErrorCodes.Offer.FixedTooHigh)]
    public void Create_ChecksTheValue(OfferKind kind, double value, string code)
    {
        var result = ProductOffer.Create(Data.Approved(price: 100), kind, (decimal)value, Start, End, Data.Merchant, Data.Now);

        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public void Create_ChecksThePeriod()
    {
        var product = Data.Approved();

        Assert.Equal(ListingsErrorCodes.Offer.PeriodInvalid, ProductOffer.Create(product, OfferKind.Percent, 10, End, Start, Data.Merchant, Data.Now).Error.Code);
        Assert.Equal(ListingsErrorCodes.Offer.PeriodInvalid, ProductOffer.Create(product, OfferKind.Percent, 10, Start.AddDays(-5), Start, Data.Merchant, Data.Now).Error.Code);
    }

    [Fact]
    public void PendingOffer_DoesNotApply_UntilApproved()
    {
        var offer = ProductOffer.Create(Data.Approved(), OfferKind.Percent, 10, Start, End, Data.Merchant, Data.Now).Value;

        Assert.False(offer.IsActiveAt(Data.Now));
        offer.Approve(Data.Staff, Data.Now);
        Assert.True(offer.IsActiveAt(Data.Now));
        Assert.False(offer.IsActiveAt(End));
    }

    [Theory]
    [InlineData(OfferKind.Percent, "15", "99.99", "15.00")]
    [InlineData(OfferKind.Percent, "33", "10.01", "3.30")]
    [InlineData(OfferKind.Fixed, "20", "100", "20")]
    public void Discount_IsRoundedToTheCurrency(OfferKind kind, string value, string price, string expected)
    {
        // Strings, not doubles: a double such as 99.99 is not exactly 99.99 once converted to decimal.
        var amount = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);
        var offer = Approved(Data.Approved(price: amount), kind, decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), offer.DiscountOn(Data.Egp(amount)).Amount);
    }

    [Fact]
    public void FixedDiscount_ThatWouldLeaveNothingToPay_IsIgnored()
    {
        var offer = Approved(Data.Approved(price: 100), OfferKind.Fixed, 60);

        Assert.Equal(0m, offer.DiscountOn(Data.Egp(50)).Amount);
    }

    [Fact]
    public void Change_SendsTheOfferBackToPending_CancelClosesIt()
    {
        var product = Data.Approved();
        var offer = Approved(product, OfferKind.Percent, 10);

        Assert.True(offer.Change(product.Price, OfferKind.Percent, 20, Start, End, Data.Now).IsSuccess);
        Assert.False(offer.IsActiveAt(Data.Now));
        Assert.True(offer.Cancel(Data.Now).IsSuccess);
        Assert.Equal(ListingsErrorCodes.Offer.Closed, offer.Change(product.Price, OfferKind.Percent, 5, Start, End, Data.Now).Error.Code);
        Assert.False(offer.IsOpen);
    }

    [Fact]
    public async Task CreateOffer_OneOfferAtATime()
    {
        var stores = new FakeStores();
        stores.Add(Data.Merchant);
        var products = new FakeProducts();
        var product = Data.Approved();
        products.Add(product);
        var offers = new FakeOffers();
        var handler = new CreateOfferHandler(stores, products, offers, new FakeUnitOfWork(), new FakeClock());

        var first = await handler.HandleAsync(new CreateOfferCommand(Data.Merchant, product.Id.Value, "percent", 10, Start, End), CancellationToken.None);
        var overlapping = await handler.HandleAsync(new CreateOfferCommand(Data.Merchant, product.Id.Value, "fixed", 5, Data.Now, End.AddDays(3)), CancellationToken.None);
        var after = await handler.HandleAsync(new CreateOfferCommand(Data.Merchant, product.Id.Value, "fixed", 5, End, End.AddDays(3)), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.Equal(ListingsErrorCodes.Offer.Overlaps, overlapping.Error.Code);
        Assert.True(after.IsSuccess);
    }

    [Fact]
    public async Task Catalog_UsesTheRunningOffer()
    {
        var stores = new FakeStores();
        stores.Add(Data.Merchant);
        var products = new FakeProducts();
        var product = Data.Approved(price: 200);
        products.Add(product);
        var offers = new FakeOffers();
        offers.Add(Approved(product, OfferKind.Percent, 25));
        var catalog = new ListingCatalog(products, stores, new OfferPricing(offers), new FakeClock());

        var quote = (await catalog.QuoteAsync([new PurchaseLineRequest(product.Id.Value, null, [], 1)], TestContext.Current.CancellationToken)).Single();

        Assert.Equal((200m, 50m, 150m), (quote.Price!.Full.Amount, quote.Price.Discount.Amount, quote.Price.Unit.Amount));
    }

    [Fact]
    public async Task OffersSection_LeavesOutStoresThatCannotSell_InsideTheQuery()
    {
        var open = Guid.NewGuid();
        var closed = Guid.NewGuid();
        var queries = new FakeOfferQueries([Item(open), Item(closed)]);
        var handler = new ListActiveOffersHandler(queries, new FakeSellingIndex(closed), new FakeFiles(), new FakeClock());

        var page = await handler.HandleAsync(new ListActiveOffersQuery(null, PageSize: 1), CancellationToken.None);

        Assert.Equal([closed], queries.Excluded);
        Assert.Equal(open, Assert.Single(page.Value.Items).StoreId);
        Assert.Equal(1, page.Value.TotalCount);
    }

    private static ActiveOfferItem Item(Guid storeId) =>
        new(Guid.NewGuid(), Guid.NewGuid(), storeId, new Dictionary<string, string> { ["ar"] = "x" }, null, 100, 10, 90, "EGP", "Percent", 10, End);

    private sealed class FakeOfferQueries(IReadOnlyList<ActiveOfferItem> items) : IOfferQueries
    {
        public IReadOnlyCollection<Guid> Excluded { get; private set; } = [];

        public Task<PagedList<ActiveOfferItem>> ListActiveAsync(DateTimeOffset now, Guid? categoryId, IReadOnlyCollection<Guid> excludedStoreIds, PageRequest page, CancellationToken cancellationToken = default)
        {
            Excluded = excludedStoreIds;
            var kept = items.Where(i => !excludedStoreIds.Contains(i.StoreId)).ToList();
            return Task.FromResult(new PagedList<ActiveOfferItem>(kept.Take(page.PageSize).ToList(), page, kept.Count));
        }

        public Task<PagedList<OfferListItem>> ListForStoreAsync(Guid storeId, PageRequest page, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedList<OfferListItem>([], page, 0));

        public Task<PagedList<OfferListItem>> ListPendingAsync(PageRequest page, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedList<OfferListItem>([], page, 0));

        public Task<PagedList<OfferListItem>> ListAllAsync(string? state, Guid? storeId, Guid? productId, PageRequest page, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedList<OfferListItem>([], page, 0));
    }
}

internal sealed class FakeOffers : IProductOfferRepository
{
    public List<ProductOffer> Items { get; } = [];

    public Task<ProductOffer?> GetByIdAsync(ProductOfferId id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

    public void Add(ProductOffer aggregate) => Items.Add(aggregate);

    public void Remove(ProductOffer aggregate) => Items.Remove(aggregate);

    public Task<IReadOnlyList<ProductOffer>> ListOpenForProductAsync(ProductId productId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProductOffer>>(Items.Where(o => o.ProductId == productId && !o.IsCancelled).ToList());

    public Task<IReadOnlyList<ProductOffer>> ListActiveAsync(IReadOnlyCollection<ProductId> productIds, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProductOffer>>(Items.Where(o => productIds.Contains(o.ProductId) && o.IsActiveAt(now)).ToList());
}
