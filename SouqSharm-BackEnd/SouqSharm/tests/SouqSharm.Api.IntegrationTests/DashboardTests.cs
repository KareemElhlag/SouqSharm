using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>GET /api/admin/dashboard/summary (by permission) and GET /api/merchant/dashboard/summary (own store only).</summary>
public sealed class DashboardTests(UserManagementApiFactory factory) : IClassFixture<UserManagementApiFactory>
{
    private static int _counter = 7_200_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_WithEveryPermission_GetsEverySection()
    {
        var admin = await AdminTokenAsync();
        using var response = await SendAsync(HttpMethod.Get, "/api/admin/dashboard/summary", admin);
        var body = await Json(response);

        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        foreach (var section in new[] { "stores", "catalog", "requests", "registrations" })
        {
            Assert.Equal(JsonValueKind.Object, body.GetProperty(section).ValueKind);
        }

        Assert.Equal(4, body.GetProperty("stores").GetProperty("byStatus").EnumerateObject().Count());
    }

    [Fact]
    public async Task Staff_SeesOnlyTheSectionsOfItsPermissions()
    {
        var admin = await AdminTokenAsync();
        var email = $"db-staff{Next()}@souqsharm.test";
        using (var create = await SendAsync(HttpMethod.Post, "/api/admin/staff", admin, new
        {
            email,
            phone = $"+20123{Next():D7}",
            password = StaffApiFactory.Password,
            firstName = "Sara",
            lastName = "Adel",
            preferredLanguage = "en",
            permissions = new[] { "orders.manage" },
        }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        }

        var staff = await LoginAsync(email);
        using var response = await SendAsync(HttpMethod.Get, "/api/admin/dashboard/summary", staff);
        var body = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Object, body.GetProperty("requests").ValueKind);
        foreach (var section in new[] { "stores", "catalog", "registrations" })
        {
            Assert.Equal(JsonValueKind.Null, body.GetProperty(section).ValueKind);
        }
    }

    [Fact]
    public async Task Registrations_CountANewCustomer()
    {
        var admin = await AdminTokenAsync();
        using var before = await SendAsync(HttpMethod.Get, "/api/admin/dashboard/summary", admin);
        var count = (await Json(before)).GetProperty("registrations").GetProperty("individuals").GetInt32();

        using (var register = await SendAsync(HttpMethod.Post, "/api/identity/register/individual", null, new
        {
            email = $"db-customer{Next()}@example.com",
            phone = $"010{Next():D8}",
            password = StaffApiFactory.Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        }))
        {
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        }

        using var after = await SendAsync(HttpMethod.Get, "/api/admin/dashboard/summary", admin);
        Assert.Equal(count + 1, (await Json(after)).GetProperty("registrations").GetProperty("individuals").GetInt32());
    }

    [Fact]
    public async Task Merchant_WithoutAStore_GetsLinkedFalse_AndACustomerGets403()
    {
        var email = $"db-merchant{Next()}@example.com";
        using (var register = await SendAsync(HttpMethod.Post, "/api/identity/register/merchant", null, new
        {
            email,
            password = StaffApiFactory.Password,
            firstName = "Omar",
            lastName = "Saleh",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        }))
        {
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        }

        var merchant = await LoginAsync(email);
        using var response = await SendAsync(HttpMethod.Get, "/api/merchant/dashboard/summary", merchant);
        var body = await Json(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(body.GetProperty("linked").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("store").ValueKind);

        var admin = await AdminTokenAsync();
        using var asStaff = await SendAsync(HttpMethod.Get, "/api/merchant/dashboard/summary", admin);
        Assert.Equal(HttpStatusCode.Forbidden, asStaff.StatusCode);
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

    private async Task<string> LoginAsync(string identifier)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/identity/auth/login", null, new { identifier, password = StaffApiFactory.Password, clientType = "mobile" });
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return body.GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? bearer, object? body = null) =>
        SendContentAsync(method, url, bearer, body is null ? null : JsonContent.Create(body));

    private async Task<HttpResponseMessage> SendContentAsync(HttpMethod method, string url, string? bearer, HttpContent? content)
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

        request.Content = content;
        return await client.SendAsync(request, Ct);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.Clone();

    private static int Next() => Interlocked.Increment(ref _counter);
}
