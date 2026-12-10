using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>The first admin comes from configuration; with the right fixed values it boots once per database.</summary>
public sealed class StaffApiFactory : ApiFactory
{
    public const string AdminEmail = "admin@souqsharm.test";
    public const string Password = "Sharm-Sun-2026!";

    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Identity:Staff:Bootstrap:Email", AdminEmail),
        ("Identity:Staff:Bootstrap:Phone", "+201009990001"),
        ("Identity:Staff:Bootstrap:Password", Password),
    ];
}

/// <summary>S1: staff accounts, /api/admin and live permissions (docs/build/14-staff-access.md).</summary>
public sealed class StaffAccessTests(StaffApiFactory factory) : IClassFixture<StaffApiFactory>
{
    private static int _counter = 7000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task BootstrapAdmin_SignsIn_AsStaff_WithEveryPermission()
    {
        var token = await AdminTokenAsync();

        Assert.Equal("staff", Payload(token).GetProperty("account_type").GetString());

        using var me = await SendAsync(HttpMethod.Get, "/api/admin/me", token);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var body = await Json(me);
        Assert.Equal(StaffApiFactory.AdminEmail, body.GetProperty("email").GetString());
        Assert.Equal(SouqSharm.SharedKernel.Abstractions.StaffPermissions.All.Count, body.GetProperty("permissions").GetArrayLength());

        // Running the bootstrap again (next start) creates nobody.
        await RunBootstrapAsync();
        using var list = await SendAsync(HttpMethod.Get, "/api/admin/staff", token);
        Assert.Equal(1, (await Json(list)).EnumerateArray().Count(s => s.GetProperty("email").GetString() == StaffApiFactory.AdminEmail));
    }

    [Fact]
    public async Task StaffWithoutThePermission_Gets403_UntilItIsGranted()
    {
        var admin = await AdminTokenAsync();
        var (id, email) = await CreateStaffAsync(admin, ["moderation"]);
        var staff = await LoginAsync(email);

        using (var me = await SendAsync(HttpMethod.Get, "/api/admin/me", staff))
        {
            Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        }

        using (var denied = await SendAsync(HttpMethod.Get, "/api/admin/staff", staff))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        using (var grant = await SendAsync(HttpMethod.Put, $"/api/admin/staff/{id}/permissions", admin, new { permissions = new[] { "moderation", "staff.manage" } }))
        {
            Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);
        }

        // Same token, no new sign-in: the permission is read live.
        using (var allowed = await SendAsync(HttpMethod.Get, "/api/admin/staff", staff))
        {
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using (var revoke = await SendAsync(HttpMethod.Put, $"/api/admin/staff/{id}/permissions", admin, new { permissions = Array.Empty<string>() }))
        {
            Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        }

        using var deniedAgain = await SendAsync(HttpMethod.Get, "/api/admin/staff", staff);
        Assert.Equal(HttpStatusCode.Forbidden, deniedAgain.StatusCode);
    }

    [Fact]
    public async Task CustomerAndAnonymous_AreKeptOutOfAdmin()
    {
        var email = $"customer{Next()}@example.com";
        using (var register = await SendAsync(HttpMethod.Post, "/api/identity/register/individual", null, new
        {
            email,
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

        var customer = await LoginAsync(email);
        using (var me = await SendAsync(HttpMethod.Get, "/api/admin/me", customer))
        {
            Assert.Equal(HttpStatusCode.Forbidden, me.StatusCode);
        }

        using (var staff = await SendAsync(HttpMethod.Get, "/api/admin/staff", customer))
        {
            Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);
        }

        using var anonymous = await SendAsync(HttpMethod.Get, "/api/admin/staff", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task UnknownPermission_IsRejected_WithTheCatalogCode()
    {
        var admin = await AdminTokenAsync();
        using var response = await SendAsync(HttpMethod.Post, "/api/admin/staff", admin, StaffBody($"x{Next()}@souqsharm.test", ["root"]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ID.Staff.UnknownPermission", (await Json(response)).GetRawText(), StringComparison.Ordinal);
    }

    private async Task<(Guid Id, string Email)> CreateStaffAsync(string admin, string[] permissions)
    {
        var email = $"staff{Next()}@souqsharm.test";
        using var response = await SendAsync(HttpMethod.Post, "/api/admin/staff", admin, StaffBody(email, permissions));
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.Created, body.GetRawText());
        return (body.GetProperty("userId").GetGuid(), email);
    }

    private static object StaffBody(string email, string[] permissions) => new
    {
        email,
        phone = $"+20100{Next():D7}",
        password = StaffApiFactory.Password,
        firstName = "Sara",
        lastName = "Adel",
        preferredLanguage = "en",
        permissions,
    };

    private async Task<string> AdminTokenAsync()
    {
        await RunBootstrapAsync();
        return await LoginAsync(StaffApiFactory.AdminEmail);
    }

    /// <summary>The host starts before the test database has tables (bootstrap skips); run it again now.</summary>
    private async Task RunBootstrapAsync()
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        foreach (var service in factory.Services.GetServices<IHostedService>().Where(s => s.GetType().Name == "StaffBootstrap"))
        {
            await service.StartAsync(Ct);
        }
    }

    private async Task<string> LoginAsync(string identifier)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/identity/auth/login", null, new { identifier, password = StaffApiFactory.Password, clientType = "mobile" });
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return body.GetProperty("accessToken").GetString()!;
    }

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

    private static JsonElement Payload(string token)
    {
        var part = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        part = part.PadRight(part.Length + ((4 - (part.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(part))).RootElement.Clone();
    }

    private static int Next() => Interlocked.Increment(ref _counter);
}
