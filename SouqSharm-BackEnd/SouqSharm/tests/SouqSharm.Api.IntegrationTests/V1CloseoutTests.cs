using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Integrations;
using SouqSharm.SharedKernel.Infrastructure.Settings;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>The bootstrap admin (every permission) for the v1 close-out checks.</summary>
public sealed class V1CloseoutApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Identity:Staff:Bootstrap:Email", StaffApiFactory.AdminEmail),
        ("Identity:Staff:Bootstrap:Phone", "+201009990003"),
        ("Identity:Staff:Bootstrap:Password", StaffApiFactory.Password),
    ];
}

/// <summary>
/// v1 close-out (docs/build/22-v1-closeout.md): staff termination, store address visibility, ownerless profile and
/// lookup by number, admin all-status lists, reviews, audit reads, paging bounds, product counts, integration inbox.
/// </summary>
public sealed class V1CloseoutTests(V1CloseoutApiFactory factory) : IClassFixture<V1CloseoutApiFactory>
{
    private static int _counter = 8_100_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ---------- staff termination

    [Fact]
    public async Task TerminatedStaff_LosesTheOldToken_Refresh_AndSignIn_AndReactivationNeedsAFreshSignIn()
    {
        var admin = await AdminTokenAsync();
        var (id, email) = await CreateStaffAsync(admin, [StaffPermissions.CatalogManage]);
        var (access, refresh) = await LoginTokensAsync(email);

        using (var before = await SendAsync(HttpMethod.Get, "/api/admin/products", access))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        using (var terminate = await SendAsync(HttpMethod.Post, $"/api/admin/staff/{id}/terminate", admin, new { reason = "Left the team" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, terminate.StatusCode);
        }

        using (var oldToken = await SendAsync(HttpMethod.Get, "/api/admin/products", access))
        {
            Assert.Contains(oldToken.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        }

        using (var refreshed = await SendAsync(HttpMethod.Post, "/api/identity/auth/refresh", null, new { refreshToken = refresh }))
        {
            Assert.NotEqual(HttpStatusCode.OK, refreshed.StatusCode);
        }

        using (var login = await LoginResponseAsync(email))
        {
            Assert.NotEqual(HttpStatusCode.OK, login.StatusCode);
        }

        using (var list = await SendAsync(HttpMethod.Get, "/api/admin/staff", admin))
        {
            var member = (await Json(list)).EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == id);
            Assert.Equal("Suspended", member.GetProperty("status").GetString());
        }

        using (var reactivate = await SendAsync(HttpMethod.Post, $"/api/admin/staff/{id}/reactivate", admin))
        {
            Assert.Equal(HttpStatusCode.NoContent, reactivate.StatusCode);
        }

        using (var stillOld = await SendAsync(HttpMethod.Get, "/api/admin/products", access))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, stillOld.StatusCode);
        }

        var (fresh, _) = await LoginTokensAsync(email);
        using var after = await SendAsync(HttpMethod.Get, "/api/admin/products", fresh);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    public async Task Terminate_Yourself_Answers409_AndIsAudited_ForOthers()
    {
        var admin = await AdminTokenAsync();
        using (var me = await SendAsync(HttpMethod.Get, "/api/admin/me", admin))
        {
            var myId = (await Json(me)).GetProperty("id").GetGuid();
            using var self = await SendAsync(HttpMethod.Post, $"/api/admin/staff/{myId}/terminate", admin, new { reason = "Test" });
            Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);
            Assert.Equal("ID.Staff.CannotTerminateSelf", (await Json(self)).GetProperty("code").GetString());
        }

        var (id, _) = await CreateStaffAsync(admin, [StaffPermissions.Moderation]);
        using (var terminate = await SendAsync(HttpMethod.Post, $"/api/admin/staff/{id}/terminate", admin, new { reason = "Contract ended" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, terminate.StatusCode);
        }

        using var audit = await SendAsync(HttpMethod.Get, $"/api/admin/audit?action=identity.staff.terminated&entityId={id}", admin);
        var body = await Json(audit);
        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
        var row = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal("identity.staff.terminated", row.GetProperty("action").GetString());
        Assert.False(row.TryGetProperty("ipAddress", out _));
        Assert.False(row.TryGetProperty("userAgent", out _));
    }

    [Fact]
    public async Task NewAdminRoutes_RequireTheirPermission()
    {
        var admin = await AdminTokenAsync();
        var (_, email) = await CreateStaffAsync(admin, [StaffPermissions.Moderation]);
        var moderator = await LoginAsync(email);

        foreach (var url in new[] { "/api/admin/products", "/api/admin/offers", "/api/admin/bookables", "/api/admin/audit", "/api/admin/dashboard/products-by-store" })
        {
            using var forbidden = await SendAsync(HttpMethod.Get, url, moderator);
            Assert.True(forbidden.StatusCode == HttpStatusCode.Forbidden, url);
        }

        using (var reviews = await SendAsync(HttpMethod.Get, "/api/admin/reviews", moderator))
        {
            Assert.Equal(HttpStatusCode.OK, reviews.StatusCode);
        }

        using var anonymous = await SendAsync(HttpMethod.Get, "/api/admin/reviews", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    // ---------- stores: address, ownerless profile, lookup by number

    [Fact]
    public async Task StoreAddress_IsHiddenUntilPublished_AndANewAddressHidesItAgain()
    {
        var admin = await AdminTokenAsync();
        var (storeId, _) = await CreateStoreAsync(admin);

        using (var noAddress = await SendAsync(HttpMethod.Put, $"/api/admin/stores/{storeId}/address-visibility", admin, new { published = true }))
        {
            Assert.Equal(HttpStatusCode.Conflict, noAddress.StatusCode);
            Assert.Equal("STR.Location.AddressMissing", (await Json(noAddress)).GetProperty("code").GetString());
        }

        await SetLocationAsync(admin, storeId, "12 Peace Road, Naama Bay");
        var store = await GetStoreAsync(admin, storeId);
        Assert.Equal("12 Peace Road, Naama Bay", store.GetProperty("location").GetProperty("address").GetString());
        Assert.False(store.GetProperty("addressPublished").GetBoolean());

        using (var publish = await SendAsync(HttpMethod.Put, $"/api/admin/stores/{storeId}/address-visibility", admin, new { published = true }))
        {
            Assert.Equal(HttpStatusCode.NoContent, publish.StatusCode);
        }

        Assert.True((await GetStoreAsync(admin, storeId)).GetProperty("addressPublished").GetBoolean());

        await SetLocationAsync(admin, storeId, "14 Peace Road, Naama Bay");
        Assert.False((await GetStoreAsync(admin, storeId)).GetProperty("addressPublished").GetBoolean());
    }

    [Fact]
    public async Task OwnerlessStore_ProfileIsSetByStaff_AndFoundByNumber()
    {
        var admin = await AdminTokenAsync();
        var (storeId, number) = await CreateStoreAsync(admin);

        using (var profile = await SendAsync(HttpMethod.Put, $"/api/admin/stores/{storeId}/profile", admin, new
        {
            sourceLanguage = "en",
            names = new Dictionary<string, string> { ["ar"] = "مخبز البحر", ["en"] = "Sea Bakery", ["ru"] = "Морская пекарня" },
            descriptions = (Dictionary<string, string>?)null,
        }))
        {
            Assert.Equal(HttpStatusCode.NoContent, profile.StatusCode);
        }

        var store = await GetStoreAsync(admin, storeId);
        Assert.Equal("Sea Bakery", store.GetProperty("name").GetProperty("en").GetString());
        Assert.Equal(JsonValueKind.Null, store.GetProperty("pendingRevisionId").ValueKind);

        using (var found = await SendAsync(HttpMethod.Get, $"/api/admin/stores?number={number}", admin))
        {
            var item = Assert.Single((await Json(found)).GetProperty("items").EnumerateArray());
            Assert.Equal(storeId, item.GetProperty("id").GetGuid());
        }

        using var invalid = await SendAsync(HttpMethod.Get, "/api/admin/stores?number=nope", admin);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    // ---------- lists, paging, counts

    [Fact]
    public async Task AdminLists_RejectUnknownFilters_AndBoundThePageSize()
    {
        var admin = await AdminTokenAsync();
        foreach (var url in new[] { "/api/admin/products?state=Lost", "/api/admin/offers?state=Lost", "/api/admin/bookables?state=Lost", "/api/admin/reviews?target=planets" })
        {
            using var invalid = await SendAsync(HttpMethod.Get, url, admin);
            Assert.True(invalid.StatusCode == HttpStatusCode.BadRequest, url);
        }

        foreach (var url in new[] { "/api/admin/products", "/api/admin/offers", "/api/admin/bookables", "/api/admin/reviews", "/api/admin/audit", "/api/admin/stores", "/api/admin/dashboard/products-by-store" })
        {
            using var page = await SendAsync(HttpMethod.Get, url + "?pageSize=1000", admin);
            var body = await Json(page);
            Assert.True(page.StatusCode == HttpStatusCode.OK, url + " " + body.GetRawText());
            Assert.Equal(100, body.GetProperty("pageSize").GetInt32());
        }
    }

    [Fact]
    public async Task AuditPages_AreStable_AndDoNotRepeatRows()
    {
        var admin = await AdminTokenAsync();
        for (var i = 0; i < 3; i++)
        {
            await LoginAsync(StaffApiFactory.AdminEmail); // each sign-in writes identity.login.succeeded
        }

        using var first = await SendAsync(HttpMethod.Get, "/api/admin/audit?pageSize=2&page=1", admin);
        using var second = await SendAsync(HttpMethod.Get, "/api/admin/audit?pageSize=2&page=2", admin);
        var a = (await Json(first)).GetProperty("items").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToList();
        var b = (await Json(second)).GetProperty("items").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToList();
        Assert.Equal(2, a.Count);
        Assert.Empty(a.Intersect(b));
    }

    // ---------- integration foundation

    [Fact]
    public async Task IntegrationInbox_RecordsAMessageOnce_AndStoresOnlyItsHash()
    {
        await AdminTokenAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var inbox = scope.ServiceProvider.GetRequiredService<IIntegrationInbox>();
        var messageId = $"msg-{Next()}";

        Assert.Equal(InboxOutcome.NoHandler, await inbox.ReceiveAsync("ERP", messageId, "stock.changed", "{\"sku\":\"A1\"}", Ct));
        Assert.Equal(InboxOutcome.Duplicate, await inbox.ReceiveAsync("erp", messageId, "stock.changed", "{\"sku\":\"A1\"}", Ct));

        var row = await scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>().IntegrationInbox.AsNoTracking()
            .SingleAsync(e => e.MessageId == messageId, Ct);
        Assert.Equal(IntegrationInbox.Sha256("{\"sku\":\"A1\"}"), row.PayloadSha256);

        var dispatched = await scope.ServiceProvider.GetRequiredService<IntegrationOutboxDispatcher>().DispatchOnceAsync(Ct);
        Assert.Equal(0, dispatched);
    }

    // ---------- helpers

    private async Task<(Guid Id, string Number)> CreateStoreAsync(string admin)
    {
        using var category = await SendAsync(HttpMethod.Post, "/api/admin/store-categories", admin, new
        {
            slug = $"v1-cat-{Next()}",
            names = new Dictionary<string, string> { ["ar"] = "مطاعم", ["en"] = "Restaurants", ["ru"] = "Рестораны" },
            allowsDirectContact = false,
            defaultCapabilities = 1,
        });
        var categoryBody = await Json(category);
        Assert.True(category.StatusCode == HttpStatusCode.Created, categoryBody.GetRawText());

        using var store = await SendAsync(HttpMethod.Post, "/api/admin/stores", admin, new
        {
            categoryId = categoryBody.GetProperty("id").GetGuid(),
            currency = "EGP",
            sourceLanguage = "en",
            name = "Test store",
            description = (string?)null,
        });
        var storeBody = await Json(store);
        Assert.True(store.StatusCode == HttpStatusCode.Created, storeBody.GetRawText());
        return (storeBody.GetProperty("storeId").GetGuid(), storeBody.GetProperty("storeNumber").GetString()!);
    }

    private async Task SetLocationAsync(string admin, Guid storeId, string address)
    {
        using var response = await SendAsync(HttpMethod.Put, $"/api/admin/stores/{storeId}/location", admin, new { latitude = 27.91, longitude = 34.33, address });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<JsonElement> GetStoreAsync(string admin, Guid storeId)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/stores/{storeId}", admin);
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return body;
    }

    private async Task<(Guid Id, string Email)> CreateStaffAsync(string admin, string[] permissions)
    {
        var email = $"v1-staff{Next()}@souqsharm.test";
        using var response = await SendAsync(HttpMethod.Post, "/api/admin/staff", admin, new
        {
            email,
            phone = $"+20112{Next():D7}",
            password = StaffApiFactory.Password,
            firstName = "Nour",
            lastName = "Kamal",
            preferredLanguage = "en",
            permissions,
        });
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.Created, body.GetRawText());
        return (body.GetProperty("userId").GetGuid(), email);
    }

    private async Task<string> AdminTokenAsync()
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        foreach (var service in factory.Services.GetServices<IHostedService>().Where(s => s.GetType().Name == "StaffBootstrap"))
        {
            await service.StartAsync(Ct);
        }

        return await LoginAsync(StaffApiFactory.AdminEmail);
    }

    private async Task<string> LoginAsync(string identifier) => (await LoginTokensAsync(identifier)).Access;

    private async Task<(string Access, string Refresh)> LoginTokensAsync(string identifier)
    {
        using var response = await LoginResponseAsync(identifier);
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return (body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    private Task<HttpResponseMessage> LoginResponseAsync(string identifier) =>
        SendAsync(HttpMethod.Post, "/api/identity/auth/login", null, new { identifier, password = StaffApiFactory.Password, clientType = "mobile" });

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? bearer, object? body = null)
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        using var request = new HttpRequestMessage(method, url);
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Ct);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static int Next() => Interlocked.Increment(ref _counter);
}
