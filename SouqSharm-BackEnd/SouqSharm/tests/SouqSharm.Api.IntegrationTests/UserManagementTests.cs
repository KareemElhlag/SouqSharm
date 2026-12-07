using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>The bootstrap admin (every permission) and room for the registrations these tests make.</summary>
public sealed class UserManagementApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Platform:RateLimiting:RegistrationPermitLimit", "100000"),
        ("Identity:Staff:Bootstrap:Email", StaffApiFactory.AdminEmail),
        ("Identity:Staff:Bootstrap:Phone", "+201009990002"),
        ("Identity:Staff:Bootstrap:Password", StaffApiFactory.Password),
    ];
}

/// <summary>User management (/api/admin/users, users.manage) and the merchant search (/api/admin/merchants).</summary>
public sealed class UserManagementTests(UserManagementApiFactory factory) : IClassFixture<UserManagementApiFactory>
{
    private static int _counter = 5_000_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_FiltersByTypeStatusAndSearch_AndNeverShowsStaff()
    {
        var admin = await AdminTokenAsync();
        var (id, email) = await RegisterIndividualAsync();

        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/users?type=individual&status=Active&search={Uri.EscapeDataString(email)}", admin);
        var body = await Json(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.Equal("Individual", item.GetProperty("accountType").GetString());
        Assert.Equal(1, body.GetProperty("totalCount").GetInt32());

        using var staff = await SendAsync(HttpMethod.Get, $"/api/admin/users?search={Uri.EscapeDataString(StaffApiFactory.AdminEmail)}", admin);
        Assert.Equal(0, (await Json(staff)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task List_UnknownType_Answers400_WithTheCatalogCode()
    {
        var admin = await AdminTokenAsync();
        using var response = await SendAsync(HttpMethod.Get, "/api/admin/users?type=staff", admin);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ID.User.TypeInvalid", (await Json(response)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Get_StaffAccount_Answers404()
    {
        var admin = await AdminTokenAsync();
        using var me = await SendAsync(HttpMethod.Get, "/api/admin/me", admin);
        var staffId = (await Json(me)).GetProperty("id").GetGuid();

        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/users/{staffId}", admin);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Suspend_EndsTheSessions_AndRestore_LetsThePersonBackIn()
    {
        var admin = await AdminTokenAsync();
        var (id, email) = await RegisterIndividualAsync();
        var customer = await LoginAsync(email);

        using (var suspend = await SendAsync(HttpMethod.Post, $"/api/admin/users/{id}/suspend", admin, new { reason = "Fraud reports" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, suspend.StatusCode);
        }

        using (var details = await SendAsync(HttpMethod.Get, $"/api/admin/users/{id}", admin))
        {
            var body = await Json(details);
            Assert.Equal("Suspended", body.GetProperty("status").GetString());
            Assert.Equal("Fraud reports", body.GetProperty("suspensionReason").GetString());
        }

        using (var oldToken = await SendAsync(HttpMethod.Get, "/api/identity/me", customer))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, oldToken.StatusCode);
        }

        using (var refused = await LoginResponseAsync(email))
        {
            Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        }

        using (var again = await SendAsync(HttpMethod.Post, $"/api/admin/users/{id}/suspend", admin, new { reason = "Twice" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        }

        using (var restore = await SendAsync(HttpMethod.Post, $"/api/admin/users/{id}/restore", admin))
        {
            Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);
        }

        await LoginAsync(email);
    }

    [Fact]
    public async Task Suspend_WithoutAReason_Answers400()
    {
        var admin = await AdminTokenAsync();
        var (id, _) = await RegisterIndividualAsync();

        using var response = await SendAsync(HttpMethod.Post, $"/api/admin/users/{id}/suspend", admin, new { reason = " " });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Close_IsFinal()
    {
        var admin = await AdminTokenAsync();
        var (id, email) = await RegisterIndividualAsync();

        using (var close = await SendAsync(HttpMethod.Post, $"/api/admin/users/{id}/close", admin, new { reason = "Requested by the customer" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, close.StatusCode);
        }

        using (var restore = await SendAsync(HttpMethod.Post, $"/api/admin/users/{id}/restore", admin))
        {
            Assert.Equal(HttpStatusCode.Conflict, restore.StatusCode);
        }

        using var refused = await LoginResponseAsync(email);
        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
    }

    [Fact]
    public async Task Merchants_Unlinked_ListsANewMerchant_NotLinkableUntilTheEmailIsConfirmed()
    {
        var admin = await AdminTokenAsync();
        var email = $"um-merchant{Next()}@example.com";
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

        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/merchants?unlinked=true&search={Uri.EscapeDataString(email)}", admin);
        var body = await Json(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var merchant = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal(email, merchant.GetProperty("email").GetString());
        Assert.False(merchant.GetProperty("canBeLinked").GetBoolean());
        Assert.Equal(JsonValueKind.Null, merchant.GetProperty("storeId").ValueKind);
    }

    [Fact]
    public async Task StaffWithoutUsersManage_Gets403()
    {
        var admin = await AdminTokenAsync();
        var email = $"um-staff{Next()}@souqsharm.test";
        using (var create = await SendAsync(HttpMethod.Post, "/api/admin/staff", admin, new
        {
            email,
            phone = $"+20111{Next():D7}",
            password = StaffApiFactory.Password,
            firstName = "Sara",
            lastName = "Adel",
            preferredLanguage = "en",
            permissions = new[] { "moderation" },
        }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        }

        var staff = await LoginAsync(email);
        using var users = await SendAsync(HttpMethod.Get, "/api/admin/users", staff);
        Assert.Equal(HttpStatusCode.Forbidden, users.StatusCode);

        using var merchants = await SendAsync(HttpMethod.Get, "/api/admin/merchants", staff);
        Assert.Equal(HttpStatusCode.Forbidden, merchants.StatusCode);
    }

    private async Task<(Guid Id, string Email)> RegisterIndividualAsync()
    {
        var email = $"um-customer{Next()}@example.com";
        using var response = await SendAsync(HttpMethod.Post, "/api/identity/register/individual", null, new
        {
            email,
            phone = $"010{Next():D8}",
            password = StaffApiFactory.Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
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

    private async Task<string> LoginAsync(string identifier)
    {
        using var response = await LoginResponseAsync(identifier);
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return body.GetProperty("accessToken").GetString()!;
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

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.Clone();

    private static int Next() => Interlocked.Increment(ref _counter);
}
