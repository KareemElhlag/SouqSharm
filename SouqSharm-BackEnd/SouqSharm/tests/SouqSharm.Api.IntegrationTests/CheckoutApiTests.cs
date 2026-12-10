using System.Net;
using System.Text.Json;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// Checkout and order retrieval over HTTP on a real database: what checkout stores, the Idempotency-Key contract,
/// and who may read a purchase request.
/// </summary>
public sealed class CheckoutApiTests(MvpApiFactory factory) : IClassFixture<MvpApiFactory>
{
    private const int Products = 1;

    private readonly MvpApi _api = new(factory);

    [Fact]
    public async Task Checkout_StoresTheRequest_TakesTheStock_AndTheCustomerAndStoreReadItBack()
    {
        var (admin, seller, productId) = await SellingProductAsync(price: 250m, stock: 5);
        var customer = await _api.CustomerAsync();
        await AddToCartAsync(customer, productId, quantity: 2);

        var placed = await CheckoutAsync(customer, MvpApi.Unique("checkout"));
        var order = Assert.Single(placed.GetProperty("orders").EnumerateArray());
        var orderId = order.GetProperty("id").GetGuid();
        Assert.Equal(seller.StoreId, order.GetProperty("storeId").GetGuid());
        Assert.Equal(500m, order.GetProperty("total").GetDecimal());
        Assert.Equal("EGP", order.GetProperty("currency").GetString());

        var details = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/orders/{orderId}", customer.Token);
        Assert.Equal(order.GetProperty("number").GetString(), details.GetProperty("number").GetString());
        Assert.Equal(customer.UserId, details.GetProperty("customerId").GetGuid());
        Assert.Equal("Requested", details.GetProperty("status").GetString());
        Assert.Equal(500m, details.GetProperty("total").GetDecimal());
        var line = Assert.Single(details.GetProperty("lines").EnumerateArray());
        Assert.Equal(productId, line.GetProperty("productId").GetGuid());
        Assert.Equal(2, line.GetProperty("quantity").GetInt32());
        Assert.Equal(250m, line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal("Requested", details.GetProperty("history").EnumerateArray().First().GetProperty("to").GetString());

        var mine = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/orders", customer.Token);
        Assert.Equal(new[] { orderId }, MvpApi.Ids(mine));

        var cart = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/cart", customer.Token);
        Assert.Empty(cart.GetProperty("lines").EnumerateArray());

        Assert.Equal(3, await StockAsync(seller, productId));

        var storeView = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/merchant/orders/{orderId}", seller.Owner.Token);
        Assert.Equal("Requested", storeView.GetProperty("status").GetString());

        var team = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/admin/order-requests/{orderId}", admin);
        Assert.Equal(seller.StoreId, team.GetProperty("storeId").GetGuid());
    }

    [Fact]
    public async Task Checkout_WithTheSameKey_ReturnsTheSameRequests_AndTakesTheStockOnce()
    {
        var (_, seller, productId) = await SellingProductAsync(price: 120m, stock: 5);
        var customer = await _api.CustomerAsync();
        await AddToCartAsync(customer, productId, quantity: 2);
        var key = MvpApi.Unique("checkout");

        var first = await CheckoutAsync(customer, key);
        var second = await CheckoutAsync(customer, key);

        Assert.Equal(first.GetProperty("checkoutId").GetGuid(), second.GetProperty("checkoutId").GetGuid());
        Assert.Equal(OrderIds(first), OrderIds(second));

        var mine = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/orders", customer.Token);
        Assert.Equal(OrderIds(first), MvpApi.Ids(mine));
        Assert.Equal(3, await StockAsync(seller, productId));
    }

    [Fact]
    public async Task Checkout_WithoutAKey_IsRefused_AndCreatesNothing()
    {
        var (_, seller, productId) = await SellingProductAsync(price: 90m, stock: 5);
        var customer = await _api.CustomerAsync();
        await AddToCartAsync(customer, productId, quantity: 1);

        Assert.Equal(HttpStatusCode.BadRequest, await _api.StatusAsync(HttpMethod.Post, "/api/checkout", customer.Token, new { lineIds = (Guid[]?)null }));

        var mine = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/orders", customer.Token);
        Assert.Empty(MvpApi.Ids(mine));
        Assert.Equal(5, await StockAsync(seller, productId));
    }

    [Fact]
    public async Task Checkout_NeedsAVerifiedAccount()
    {
        var (_, seller, productId) = await SellingProductAsync(price: 90m, stock: 5);
        var unverified = await _api.CustomerAsync(verified: false);
        await AddToCartAsync(unverified, productId, quantity: 1);

        var status = await _api.StatusAsync(HttpMethod.Post, "/api/checkout", unverified.Token, new { lineIds = (Guid[]?)null }, MvpApi.Unique("checkout"));

        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Equal(5, await StockAsync(seller, productId));
    }

    [Fact]
    public async Task APurchaseRequest_IsReadOnlyByItsCustomer_ItsStore_AndTheTeam()
    {
        var (_, seller, productId) = await SellingProductAsync(price: 75m, stock: 5);
        var customer = await _api.CustomerAsync();
        await AddToCartAsync(customer, productId, quantity: 1);
        var orderId = OrderIds(await CheckoutAsync(customer, MvpApi.Unique("checkout"))).Single();

        var otherCustomer = await _api.CustomerAsync();
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/orders/{orderId}", otherCustomer.Token));
        var theirs = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/orders", otherCustomer.Token);
        Assert.DoesNotContain(orderId, MvpApi.Ids(theirs));

        var admin = await _api.AdminAsync();
        var otherSeller = await _api.ActiveStoreAsync(admin, Products);
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/merchant/orders/{orderId}", otherSeller.Owner.Token));
        var otherStoreOrders = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/merchant/orders", otherSeller.Owner.Token);
        Assert.DoesNotContain(orderId, MvpApi.Ids(otherStoreOrders));

        Assert.Equal(HttpStatusCode.Forbidden, await _api.StatusAsync(HttpMethod.Get, $"/api/orders/{orderId}", seller.Owner.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, await _api.StatusAsync(HttpMethod.Get, $"/api/orders/{orderId}", null));
    }

    // ---------- helpers

    private async Task<(string Admin, MvpApi.Seller Seller, Guid ProductId)> SellingProductAsync(decimal price, int stock)
    {
        var admin = await _api.AdminAsync();
        var seller = await _api.ActiveStoreAsync(admin, Products);
        var category = await _api.ProductCategoryAsync(admin);
        var productId = await _api.ApprovedProductAsync(admin, seller, category, MvpApi.Unique("Lantern"), price, stock);
        return (admin, seller, productId);
    }

    private Task AddToCartAsync(MvpApi.Account customer, Guid productId, int quantity) =>
        _api.ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/cart/lines", customer.Token, new
        {
            productId,
            variantId = (Guid?)null,
            extraIds = (Guid[]?)null,
            quantity,
        });

    private Task<JsonElement> CheckoutAsync(MvpApi.Account customer, string key) =>
        _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Post, "/api/checkout", customer.Token, new { lineIds = (Guid[]?)null }, key);

    private async Task<int> StockAsync(MvpApi.Seller seller, Guid productId) =>
        (await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/merchant/products/{productId}", seller.Owner.Token))
            .GetProperty("totalStock").GetInt32();

    private static List<Guid> OrderIds(JsonElement checkout) =>
        checkout.GetProperty("orders").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ToList();
}
