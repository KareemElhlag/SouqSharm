using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>Login, tokens, refresh rotation, sessions, cookies and CSRF, end to end (docs/build/08-authentication.md).</summary>
public sealed class AuthTests(AuthApiFactory factory) : IClassFixture<AuthApiFactory>
{
    private const string Password = "Sharm-Sun-2026!";
    private static int _counter = 5000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ---------- Login + the token itself ----------

    [Fact]
    public async Task MobileLogin_ReturnsAnEs256AccessToken_WithTheExpectedClaims()
    {
        var account = await RegisterIndividualAsync();
        var login = await LoginAsync(account.Email, "mobile");

        var header = Part(login.AccessToken, 0);
        var payload = Part(login.AccessToken, 1);

        Assert.Equal("ES256", header.GetProperty("alg").GetString());
        Assert.Equal("at+jwt", header.GetProperty("typ").GetString());
        Assert.False(string.IsNullOrEmpty(header.GetProperty("kid").GetString()));

        Assert.Equal("https://localhost/souqsharm-dev", payload.GetProperty("iss").GetString());
        Assert.Equal("souqsharm-api", payload.GetProperty("aud").GetString());
        Assert.Equal(account.UserId.ToString(), payload.GetProperty("sub").GetString());
        Assert.Equal(login.SessionId.ToString(), payload.GetProperty("sid").GetString());
        Assert.False(string.IsNullOrEmpty(payload.GetProperty("jti").GetString()));
        Assert.Equal(15 * 60, payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64());
        Assert.Equal(payload.GetProperty("iat").GetInt64(), payload.GetProperty("nbf").GetInt64());
        Assert.True(payload.TryGetProperty("auth_time", out _));
        Assert.Equal("pwd", payload.GetProperty("amr")[0].GetString());
        Assert.Equal("individual", payload.GetProperty("account_type").GetString());
        Assert.False(payload.GetProperty("verified").GetBoolean());
        Assert.Equal("ar", payload.GetProperty("lang").GetString());

        // No personal data inside a token anyone holding it can read.
        Assert.DoesNotContain(account.Email, payload.GetRawText(), StringComparison.OrdinalIgnoreCase);

        using var me = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: login.AccessToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(account.Email, (await Json(me)).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_WithThePhoneNumber_InLocalFormat_Works()
    {
        var account = await RegisterIndividualAsync();
        var login = await LoginAsync(account.LocalPhone, "mobile");
        Assert.False(string.IsNullOrEmpty(login.AccessToken));
    }

    [Fact]
    public async Task StoreLogin_CarriesTheStoreClaims()
    {
        var store = await RegisterStoreAsync();
        var payload = Part((await LoginAsync(store.Email, "mobile")).AccessToken, 1);

        Assert.Equal("store", payload.GetProperty("account_type").GetString());
        Assert.Equal(store.StoreNumber, payload.GetProperty("store_number").GetString());
    }

    [Fact]
    public async Task WrongPassword_AndUnknownAccount_GetTheSameAnswer()
    {
        var account = await RegisterIndividualAsync();

        using var wrong = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = "Not-The-Password-1", clientType = "mobile" });
        using var unknown = await PostAsync("/api/identity/auth/login", new { identifier = $"nobody{Next()}@example.com", password = Password, clientType = "mobile" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal("ID.User.InvalidCredentials", (await Json(wrong)).GetProperty("code").GetString());
        Assert.Equal("ID.User.InvalidCredentials", (await Json(unknown)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task FiveWrongPasswords_LockTheAccount_EvenForTheRightPassword()
    {
        var account = await RegisterIndividualAsync();
        HttpStatusCode last = default;
        for (var i = 0; i < 5; i++)
        {
            using var attempt = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = "Wrong-Password-" + i, clientType = "mobile" });
            last = attempt.StatusCode;
        }

        using var right = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = Password, clientType = "mobile" });

        Assert.Equal(HttpStatusCode.Forbidden, last);
        Assert.Equal(HttpStatusCode.Forbidden, right.StatusCode);
        Assert.Equal("ID.User.LockedOut", (await Json(right)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task UnknownClientType_Returns400()
    {
        var account = await RegisterIndividualAsync();
        using var response = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = Password, clientType = "desktop" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ID.Auth.InvalidClientType", (await Json(response)).GetRawText(), StringComparison.Ordinal);
    }

    // ---------- Token checks ----------

    [Fact]
    public async Task TamperedOrUnsignedTokens_AreRejected()
    {
        var login = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");
        var parts = login.AccessToken.Split('.');

        var badSignature = $"{parts[0]}.{parts[1]}.{(parts[2][0] == 'A' ? 'B' : 'A')}{parts[2][1..]}";
        var unsigned = $"{Base64Url("{\"alg\":\"none\",\"typ\":\"at+jwt\"}")}.{parts[1]}.";
        var otherPayload = $"{parts[0]}.{Base64Url(Part(login.AccessToken, 1).GetRawText().Replace("\"individual\"", "\"store\"", StringComparison.Ordinal))}.{parts[2]}";

        foreach (var token in new[] { badSignature, unsigned, otherPayload, "not-a-jwt" })
        {
            using var response = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: token);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Jwks_PublishesThePublicKeyOfTheTokens_AndNoPrivatePart()
    {
        var login = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");
        using var response = await SendAsync(HttpMethod.Get, "/.well-known/jwks.json");
        var key = (await Json(response)).GetProperty("keys").EnumerateArray()
            .Single(k => k.GetProperty("kid").GetString() == Part(login.AccessToken, 0).GetProperty("kid").GetString());

        Assert.Equal("EC", key.GetProperty("kty").GetString());
        Assert.Equal("P-256", key.GetProperty("crv").GetString());
        Assert.Equal("ES256", key.GetProperty("alg").GetString());
        Assert.False(key.TryGetProperty("d", out _));

        using var discovery = await SendAsync(HttpMethod.Get, "/.well-known/openid-configuration");
        Assert.EndsWith("/.well-known/jwks.json", (await Json(discovery)).GetProperty("jwks_uri").GetString(), StringComparison.Ordinal);
    }

    // ---------- Refresh rotation ----------

    [Fact]
    public async Task Refresh_RotatesTheTokens_AndAReusedTokenEndsTheSession()
    {
        var first = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");

        using var refreshed = await PostAsync("/api/identity/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = Tokens(await Json(refreshed));
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(first.SessionId, second.SessionId);

        // Someone replays the old token: treated as stolen, the whole session dies.
        using var replay = await PostAsync("/api/identity/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("ID.Auth.RefreshTokenReused", (await Json(replay)).GetProperty("code").GetString());

        using var afterTheft = await PostAsync("/api/identity/auth/refresh", new { refreshToken = second.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, afterTheft.StatusCode);

        using var me = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: second.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task UnknownRefreshToken_Returns401()
    {
        using var response = await PostAsync("/api/identity/auth/refresh", new { refreshToken = "made-up-token" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("ID.Auth.InvalidRefreshToken", (await Json(response)).GetProperty("code").GetString());
    }

    // ---------- Logout and sessions ----------

    [Fact]
    public async Task Logout_StopsTheAccessTokenImmediately()
    {
        var login = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");

        using var before = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: login.AccessToken);
        using var logout = await SendAsync(HttpMethod.Post, "/api/identity/auth/logout", bearer: login.AccessToken);
        using var after = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: login.AccessToken);
        using var refresh = await PostAsync("/api/identity/auth/refresh", new { refreshToken = login.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task LogoutAll_EndsEveryDevice()
    {
        var account = await RegisterIndividualAsync();
        var phone = await LoginAsync(account.Email, "mobile");
        var laptop = await LoginAsync(account.Email, "mobile");

        using var logoutAll = await SendAsync(HttpMethod.Post, "/api/identity/auth/logout-all", bearer: phone.AccessToken);
        using var laptopMe = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: laptop.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, logoutAll.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, laptopMe.StatusCode);
    }

    [Fact]
    public async Task Sessions_AreListed_AndAnotherDeviceCanBeEnded()
    {
        var account = await RegisterIndividualAsync();
        var phone = await LoginAsync(account.Email, "mobile", device: "Pixel 9");
        var laptop = await LoginAsync(account.Email, "mobile", device: "Laptop");

        using var list = await SendAsync(HttpMethod.Get, "/api/identity/sessions", bearer: phone.AccessToken);
        var sessions = (await Json(list)).EnumerateArray().ToList();
        Assert.Equal(2, sessions.Count);
        Assert.Equal(phone.SessionId, sessions.Single(s => s.GetProperty("isCurrent").GetBoolean()).GetProperty("id").GetGuid());
        Assert.Contains(sessions, s => s.GetProperty("deviceName").GetString() == "Laptop");

        using var end = await SendAsync(HttpMethod.Delete, $"/api/identity/sessions/{laptop.SessionId}", bearer: phone.AccessToken);
        using var laptopMe = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: laptop.AccessToken);
        using var phoneMe = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: phone.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, end.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, laptopMe.StatusCode);
        Assert.Equal(HttpStatusCode.OK, phoneMe.StatusCode);
    }

    [Fact]
    public async Task SomeoneElsesSession_LooksLikeItDoesNotExist()
    {
        var mine = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");
        var theirs = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");

        using var response = await SendAsync(HttpMethod.Delete, $"/api/identity/sessions/{theirs.SessionId}", bearer: mine.AccessToken);
        using var theirMe = await SendAsync(HttpMethod.Get, "/api/identity/me", bearer: theirs.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, theirMe.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoints_WithoutAToken_Return401()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/identity/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("GEN.Unauthorized", (await Json(response)).GetProperty("code").GetString());
    }

    // ---------- Web: cookies + CSRF ----------

    [Fact]
    public async Task WebLogin_SetsHardenedCookies_AndPutsNoTokenInTheBody()
    {
        var account = await RegisterIndividualAsync();
        using var response = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = Password, clientType = "web" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.False(body.TryGetProperty("accessToken", out _));
        Assert.False(body.TryGetProperty("refreshToken", out _));

        var cookies = SetCookies(response);
        AssertCookie(cookies["__Host-ss_at"], httpOnly: true, path: "/");
        AssertCookie(cookies["__Secure-ss_rt"], httpOnly: true, path: "/api/identity/auth");
        AssertCookie(cookies["__Host-ss_csrf"], httpOnly: false, path: "/");
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WebCookies_Authenticate_AndStateChangesNeedTheCsrfHeader()
    {
        var account = await RegisterIndividualAsync();
        using var login = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = Password, clientType = "web" });
        var jar = SetCookies(login).ToDictionary(c => c.Key, c => Value(c.Value));

        using var me = await SendAsync(HttpMethod.Get, "/api/identity/me", cookies: jar);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var noCsrf = await SendAsync(HttpMethod.Post, "/api/identity/auth/logout", cookies: jar);
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
        Assert.Equal("ID.Auth.CsrfTokenInvalid", (await Json(noCsrf)).GetProperty("code").GetString());

        using var wrongCsrf = await SendAsync(HttpMethod.Post, "/api/identity/auth/logout", cookies: jar, csrf: "forged");
        Assert.Equal(HttpStatusCode.Forbidden, wrongCsrf.StatusCode);

        using var logout = await SendAsync(HttpMethod.Post, "/api/identity/auth/logout", cookies: jar, csrf: jar["__Host-ss_csrf"]);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.All(SetCookies(logout).Values, cookie => Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase));

        using var afterLogout = await SendAsync(HttpMethod.Get, "/api/identity/me", cookies: jar);
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task WebRefresh_UsesTheCookie_AndRotatesIt()
    {
        var account = await RegisterIndividualAsync();
        using var login = await PostAsync("/api/identity/auth/login", new { identifier = account.Email, password = Password, clientType = "web" });
        var jar = SetCookies(login).ToDictionary(c => c.Key, c => Value(c.Value));

        using var refresh = await SendAsync(HttpMethod.Post, "/api/identity/auth/refresh", cookies: jar, csrf: jar["__Host-ss_csrf"]);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var renewed = SetCookies(refresh);
        Assert.NotEqual(jar["__Secure-ss_rt"], Value(renewed["__Secure-ss_rt"]));
        Assert.NotEqual(jar["__Host-ss_at"], Value(renewed["__Host-ss_at"]));
    }

    [Fact]
    public async Task BearerRequests_DoNotNeedCsrf()
    {
        var login = await LoginAsync((await RegisterIndividualAsync()).Email, "mobile");
        using var logout = await SendAsync(HttpMethod.Post, "/api/identity/auth/logout", bearer: login.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    // ---------- Helpers ----------

    private sealed record Account(Guid UserId, string Email, string LocalPhone, string? StoreNumber);

    private sealed record LoginTokens(Guid SessionId, string AccessToken, string RefreshToken);

    private static int Next() => Interlocked.Increment(ref _counter);

    private static (string Email, string LocalPhone) NewIdentity()
    {
        var n = Next();
        return ($"auth{n}.{Guid.NewGuid():N}@example.com", $"010{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}");
    }

    private async Task<Account> RegisterIndividualAsync()
    {
        var (email, phone) = NewIdentity();
        using var response = await PostAsync("/api/identity/register/individual", new
        {
            email,
            phone,
            password = Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return new Account((await Json(response)).GetProperty("userId").GetGuid(), email, phone, null);
    }

    private async Task<Account> RegisterStoreAsync()
    {
        var (email, phone) = NewIdentity();
        using var response = await PostAsync("/api/identity/register/store", new
        {
            email,
            phone,
            password = Password,
            storeName = new Dictionary<string, string> { ["ar"] = "مطعم منى" },
            ownerName = "Mona Hassan",
            activity = "restaurant",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        return new Account(body.GetProperty("userId").GetGuid(), email, phone, body.GetProperty("storeNumber").GetString());
    }

    private async Task<LoginTokens> LoginAsync(string identifier, string clientType, string? device = null)
    {
        using var response = await PostAsync("/api/identity/auth/login", new { identifier, password = Password, clientType, deviceName = device });
        var body = await Json(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return Tokens(body);
    }

    private static LoginTokens Tokens(JsonElement body) => new(
        body.GetProperty("sessionId").GetGuid(),
        body.GetProperty("accessToken").GetString()!,
        body.GetProperty("refreshToken").GetString()!);

    private HttpClient Client()
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        // https so Secure cookies behave as in a browser; cookies are handled by hand to inspect them.
        return factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
    }

    private async Task<HttpResponseMessage> PostAsync(string url, object body)
    {
        using var client = Client();
        return await client.PostAsJsonAsync(url, body, Ct);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string url,
        string? bearer = null,
        IReadOnlyDictionary<string, string>? cookies = null,
        string? csrf = null)
    {
        using var client = Client();
        using var request = new HttpRequestMessage(method, url);
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (cookies is not null)
        {
            request.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value}")));
        }

        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-Token", csrf);
        }

        return await client.SendAsync(request, Ct);
    }

    private static Dictionary<string, string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.ToDictionary(v => v[..v.IndexOf('=', StringComparison.Ordinal)], v => v)
            : [];

    private static string Value(string setCookie)
    {
        var start = setCookie.IndexOf('=', StringComparison.Ordinal) + 1;
        var end = setCookie.IndexOf(';', start);
        return end < 0 ? setCookie[start..] : setCookie[start..end];
    }

    private static void AssertCookie(string setCookie, bool httpOnly, string path)
    {
        var lower = setCookie.ToLowerInvariant();
        Assert.Contains("secure", lower, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", lower, StringComparison.Ordinal);
        Assert.Contains($"path={path}", lower, StringComparison.Ordinal);
        Assert.Equal(httpOnly, lower.Contains("httponly", StringComparison.Ordinal));
        Assert.DoesNotContain("domain=", lower, StringComparison.Ordinal);
    }

    private static JsonElement Part(string jwt, int index)
    {
        var segment = jwt.Split('.')[index].Replace('-', '+').Replace('_', '/');
        segment = segment.PadRight(segment.Length + ((4 - (segment.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Convert.FromBase64String(segment)).RootElement.Clone();
    }

    private static string Base64Url(string json) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
}
