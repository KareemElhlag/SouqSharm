using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>GET/PUT /api/admin/settings (settings.manage): runtime values over appsettings, validation, reset, no secrets.</summary>
public sealed class PlatformSettingsTests(UserManagementApiFactory factory) : IClassFixture<UserManagementApiFactory>
{
    private static int _counter = 7_100_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Update_StoresTheValues_AndResetGoesBackToAppsettings()
    {
        var admin = await AdminTokenAsync();

        using (var update = await SendAsync(HttpMethod.Put, "/api/admin/settings", admin, new
        {
            whatsAppNumber = "+201001234567",
            orderMessageTemplates = new Dictionary<string, string> { ["en"] = "Hi, I am {name}: {orders}" },
            languages = new[] { "ar", "en" },
        }))
        {
            var body = await Json(update);
            Assert.True(update.StatusCode == HttpStatusCode.OK, body.GetRawText());
            Assert.Equal(("+201001234567", "database"), (body.GetProperty("whatsAppNumber").GetProperty("value").GetString(), body.GetProperty("whatsAppNumber").GetProperty("source").GetString()));
            Assert.Equal(2, body.GetProperty("languages").GetProperty("value").GetArrayLength());
        }

        using var reset = await SendAsync(HttpMethod.Put, "/api/admin/settings", admin, new { reset = new[] { "whatsAppNumber", "languages" } });
        var after = await Json(reset);
        Assert.Equal("appsettings", after.GetProperty("whatsAppNumber").GetProperty("source").GetString());
        Assert.Equal("appsettings", after.GetProperty("languages").GetProperty("source").GetString());
        Assert.Equal("database", after.GetProperty("orderMessageTemplates").GetProperty("source").GetString());
    }

    [Theory]
    [InlineData("{\"whatsAppNumber\":\"01001234567\"}", "PLT.Settings.WhatsAppInvalid")]
    [InlineData("{\"languages\":[]}", "PLT.Settings.LanguagesInvalid")]
    [InlineData("{\"languages\":[\"de\"]}", "PLT.Settings.LanguagesInvalid")]
    [InlineData("{\"orderMessageTemplates\":{\"en\":\"Hi {name}\"}}", "PLT.Settings.TemplateInvalid")]
    [InlineData("{\"bookingMessageTemplates\":{\"en\":\"Hi {name} {bookings} {password}\"}}", "PLT.Settings.TemplateInvalid")]
    [InlineData("{\"reset\":[\"jwtSigningKeys\"]}", "PLT.Settings.ResetUnknown")]
    public async Task InvalidValues_Answer400_WithTheCatalogCode(string json, string code)
    {
        var admin = await AdminTokenAsync();
        using var response = await SendRawAsync(HttpMethod.Put, "/api/admin/settings", admin, json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, (await Json(response)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Get_ShowsNoSecrets()
    {
        var admin = await AdminTokenAsync();
        using var response = await SendAsync(HttpMethod.Get, "/api/admin/settings", admin);
        var text = (await Json(response)).GetRawText();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        foreach (var secret in new[] { "jwt", "signingKey", "smtp", "password", "pepper" })
        {
            Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task StaffWithoutSettingsManage_Gets403()
    {
        var admin = await AdminTokenAsync();
        var email = $"st-staff{Next()}@souqsharm.test";
        using (var create = await SendAsync(HttpMethod.Post, "/api/admin/staff", admin, new
        {
            email,
            phone = $"+20122{Next():D7}",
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
        using var response = await SendAsync(HttpMethod.Get, "/api/admin/settings", staff);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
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

    private Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string url, string? bearer, string json) =>
        SendContentAsync(method, url, bearer, new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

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
