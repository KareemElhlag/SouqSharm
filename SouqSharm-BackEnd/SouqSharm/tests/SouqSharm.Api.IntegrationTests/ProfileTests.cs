using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>PUT /api/identity/me/profile: the customer's own name, language and city.</summary>
public sealed class ProfileTests(UserManagementApiFactory factory) : IClassFixture<UserManagementApiFactory>
{
    private static int _counter = 6_000_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Customer_UpdatesTheProfile_AndGetMeShowsIt()
    {
        var token = await CustomerTokenAsync();

        using (var update = await SendAsync(HttpMethod.Put, "/api/identity/me/profile", token, new
        {
            firstName = " Mona ",
            lastName = "Saleh",
            preferredLanguage = "en",
            city = "Sharm El Sheikh",
        }))
        {
            var body = await Json(update);
            Assert.True(update.StatusCode == HttpStatusCode.OK, body.GetRawText());
            Assert.Equal("Mona", body.GetProperty("profile").GetProperty("firstName").GetString());
        }

        using var me = await SendAsync(HttpMethod.Get, "/api/identity/me", token);
        var account = await Json(me);
        Assert.Equal("en", account.GetProperty("account").GetProperty("preferredLanguage").GetString());
        Assert.Equal(("Saleh", "Sharm El Sheikh"), (account.GetProperty("profile").GetProperty("lastName").GetString(), account.GetProperty("profile").GetProperty("city").GetString()));
    }

    [Fact]
    public async Task EmptyCity_ClearsIt()
    {
        var token = await CustomerTokenAsync();
        using (await SendAsync(HttpMethod.Put, "/api/identity/me/profile", token, new { firstName = "Mona", lastName = "Hassan", preferredLanguage = "ar", city = "Cairo" }))
        {
        }

        using var cleared = await SendAsync(HttpMethod.Put, "/api/identity/me/profile", token, new { firstName = "Mona", lastName = "Hassan", preferredLanguage = "ar", city = "" });
        Assert.Equal(JsonValueKind.Null, (await Json(cleared)).GetProperty("profile").GetProperty("city").ValueKind);
    }

    [Theory]
    [InlineData("", "Hassan", "ar", "ID.Name.Invalid")]
    [InlineData("Mona", "Hassan", "xx", "ID.Registration.LanguageUnsupported")]
    public async Task InvalidValues_Answer400_WithTheCatalogCode(string firstName, string lastName, string language, string code)
    {
        var token = await CustomerTokenAsync();
        using var response = await SendAsync(HttpMethod.Put, "/api/identity/me/profile", token, new { firstName, lastName, preferredLanguage = language, city = (string?)null });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, (await Json(response)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TooLongCity_Answers400()
    {
        var token = await CustomerTokenAsync();
        using var response = await SendAsync(HttpMethod.Put, "/api/identity/me/profile", token, new { firstName = "Mona", lastName = "Hassan", preferredLanguage = "ar", city = new string('x', 101) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ID.Profile.CityInvalid", (await Json(response)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Merchant_Gets403()
    {
        var email = $"pf-merchant{Next()}@example.com";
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

        var token = await LoginAsync(email);
        using var response = await SendAsync(HttpMethod.Put, "/api/identity/me/profile", token, new { firstName = "Omar", lastName = "Saleh", preferredLanguage = "ar" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<string> CustomerTokenAsync()
    {
        var email = $"pf-customer{Next()}@example.com";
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

        return await LoginAsync(email);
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

    private static int Next() => Interlocked.Increment(ref _counter);
}
