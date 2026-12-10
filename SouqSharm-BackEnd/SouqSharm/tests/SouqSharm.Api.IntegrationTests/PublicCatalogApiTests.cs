using System.Net;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// The anonymous catalog over HTTP on a real database: approved items of active stores are visible; pending, rejected,
/// archived items, draft stores and items of a suspended store are not.
/// </summary>
public sealed class PublicCatalogApiTests(MvpApiFactory factory) : IClassFixture<MvpApiFactory>
{
    private const int ProductsAndActivities = 1 | 4;

    private readonly MvpApi _api = new(factory);

    [Fact]
    public async Task Products_OnlyApprovedOnesAreListedAndReadable()
    {
        var admin = await _api.AdminAsync();
        var seller = await _api.ActiveStoreAsync(admin, ProductsAndActivities);
        var category = await _api.ProductCategoryAsync(admin);

        var approved = await _api.ApprovedProductAsync(admin, seller, category, MvpApi.Unique("Lantern"));
        var pending = await _api.PendingProductAsync(seller, category, MvpApi.Unique("Rug"));

        var rejected = await _api.PendingProductAsync(seller, category, MvpApi.Unique("Vase"));
        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/admin/products/{rejected}/reject", admin, new
        {
            version = await _api.ProductVersionAsync(admin, rejected),
            reason = "Blurry photos",
        });

        var archived = await _api.ApprovedProductAsync(admin, seller, category, MvpApi.Unique("Basket"));
        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/merchant/products/{archived}/archive", seller.Owner.Token);

        var listed = MvpApi.Ids(await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/products?storeId={seller.StoreId}", null));
        Assert.Equal(new[] { approved }, listed);

        var page = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/products/{approved}", null);
        Assert.Equal(approved, page.GetProperty("id").GetGuid());

        foreach (var hidden in new[] { pending, rejected, archived })
        {
            Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/products/{hidden}", null));
        }
    }

    [Fact]
    public async Task Activities_OnlyApprovedOnesAreListedAndReadable()
    {
        var admin = await _api.AdminAsync();
        var seller = await _api.ActiveStoreAsync(admin, ProductsAndActivities);
        var category = await _api.ActivityCategoryAsync(admin);

        var approved = await _api.ApprovedActivityAsync(admin, seller, category, MvpApi.Unique("Desert safari"));
        var pending = await _api.PendingActivityAsync(seller, category, MvpApi.Unique("Glass boat"));

        var listed = MvpApi.Ids(await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/activities?pageSize=100", null));
        Assert.Contains(approved, listed);
        Assert.DoesNotContain(pending, listed);

        var page = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/activities/{approved}", null);
        Assert.Equal(approved, page.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/activities/{pending}", null));
    }

    [Fact]
    public async Task Stores_DraftStoresAreHidden_ActiveStoresAreListed()
    {
        var admin = await _api.AdminAsync();
        var active = await _api.ActiveStoreAsync(admin, ProductsAndActivities);
        var draft = await _api.DraftStoreAsync(admin, ProductsAndActivities);

        var listed = MvpApi.Ids(await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/stores?pageSize=100", null));
        Assert.Contains(active.StoreId, listed);
        Assert.DoesNotContain(draft, listed);

        await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/stores/{active.StoreId}", null);
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/stores/{draft}", null));
    }

    [Fact]
    public async Task ASuspendedStore_AndItsItems_LeaveTheCatalog()
    {
        var admin = await _api.AdminAsync();
        var seller = await _api.ActiveStoreAsync(admin, ProductsAndActivities);
        var product = await _api.ApprovedProductAsync(admin, seller, await _api.ProductCategoryAsync(admin), MvpApi.Unique("Lamp"));
        var activity = await _api.ApprovedActivityAsync(admin, seller, await _api.ActivityCategoryAsync(admin), MvpApi.Unique("Quad ride"));
        await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/products/{product}", null);
        await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/activities/{activity}", null);

        await _api.ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/admin/stores/{seller.StoreId}/suspend", admin, new { reason = "Licence check" });

        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/stores/{seller.StoreId}", null));
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/products/{product}", null));
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/activities/{activity}", null));
        Assert.Empty(MvpApi.Ids(await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/products?storeId={seller.StoreId}", null)));
    }
}
