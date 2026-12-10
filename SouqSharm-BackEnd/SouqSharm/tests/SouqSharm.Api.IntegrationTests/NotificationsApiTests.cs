using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedServices.Notifications.Development;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// The in-app notification center end to end: a real event (password changed) creates it through the domain-event
/// outbox consumer (ADR-0014), so it appears within a poll or two, exactly once; only its owner sees it.
/// </summary>
public sealed class NotificationsApiTests(AuthApiFactory factory) : IClassFixture<AuthApiFactory>
{
    private const string Password = "Sharm-Sun-2026!";
    private const string NewPassword = "Red-Sea-Coral-77";
    private static int _counter = 5000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PasswordChange_CreatesAnInAppNotification_AndAnEmail_InTheUsersLanguage()
    {
        var (email, token) = await RegisterAndLoginAsync();
        await ChangePasswordAsync(token);

        var items = await WaitForItemsAsync(token, 1);
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("ID.Password.Changed", items[0].GetProperty("type").GetString());
        Assert.Equal("تم تغيير كلمة مرور حسابك في سوق شرم", items[0].GetProperty("title").GetString());
        Assert.Equal(1, await UnreadAsync(token));

        // The same template also went out by email (through the durable outbox).
        var log = factory.Services.GetRequiredService<DevelopmentMessageLog>();
        for (var i = 0; i < 50 && !log.For(email).Any(m => m.Subject == "تم تغيير كلمة مرور حسابك في سوق شرم"); i++)
        {
            await Task.Delay(100, Ct);
        }

        Assert.Contains(log.For(email), m => m.Subject == "تم تغيير كلمة مرور حسابك في سوق شرم");
    }

    [Fact]
    public async Task OnlyTheOwner_CanMarkItRead_OthersGet404()
    {
        var (_, owner) = await RegisterAndLoginAsync();
        var (_, stranger) = await RegisterAndLoginAsync();
        await ChangePasswordAsync(owner);
        var id = (await WaitForItemsAsync(owner, 1))[0].GetProperty("id").GetString();

        using (var other = await SendAsync(HttpMethod.Post, $"/api/notifications/{id}/read", stranger))
        {
            Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
            Assert.Equal("NTF.Notification.NotFound", (await Json(other)).GetProperty("code").GetString());
        }

        using (var strangersList = await SendAsync(HttpMethod.Get, "/api/notifications", stranger))
        {
            Assert.Equal(0, (await Json(strangersList)).GetProperty("items").GetArrayLength());
        }

        Assert.Equal(1, await UnreadAsync(owner));
        using (var read = await SendAsync(HttpMethod.Post, $"/api/notifications/{id}/read", owner))
        {
            Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        }

        Assert.Equal(0, await UnreadAsync(owner));
    }

    [Fact]
    public async Task ReadAll_ClearsTheCount_AndUnreadOnlyFiltersThem()
    {
        var (_, token) = await RegisterAndLoginAsync();
        await ChangePasswordAsync(token);
        await WaitForItemsAsync(token, 1);

        using (var readAll = await SendAsync(HttpMethod.Post, "/api/notifications/read-all", token))
        {
            Assert.Equal(HttpStatusCode.NoContent, readAll.StatusCode);
        }

        Assert.Equal(0, await UnreadAsync(token));
        using var unread = await SendAsync(HttpMethod.Get, "/api/notifications?unreadOnly=true", token);
        Assert.Equal(0, (await Json(unread)).GetProperty("items").GetArrayLength());
        using var all = await SendAsync(HttpMethod.Get, "/api/notifications", token);
        Assert.Equal(1, (await Json(all)).GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task WithoutSigningIn_Returns401()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/notifications", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>The notice is delivered by the outbox worker (2s poll): wait until it lands, then it must be exactly the expected count.</summary>
    private async Task<JsonElement> WaitForItemsAsync(string token, int expected)
    {
        for (var i = 0; i < 100; i++)
        {
            using var list = await SendAsync(HttpMethod.Get, "/api/notifications", token);
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            var items = (await Json(list)).GetProperty("items");
            if (items.GetArrayLength() >= expected)
            {
                return items.Clone();
            }

            await Task.Delay(100, Ct);
        }

        throw new InvalidOperationException($"Notification did not arrive within 10s (expected {expected}).");
    }

    private async Task<int> UnreadAsync(string token)
    {
        using var count = await SendAsync(HttpMethod.Get, "/api/notifications/unread-count", token);
        Assert.Equal(HttpStatusCode.OK, count.StatusCode);
        return (await Json(count)).GetProperty("count").GetInt32();
    }

    private async Task ChangePasswordAsync(string token)
    {
        using var change = await SendAsync(HttpMethod.Post, "/api/identity/password/change", token, new { currentPassword = Password, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
    }

    private async Task<(string Email, string AccessToken)> RegisterAndLoginAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        var email = $"ntf{n}.{Guid.NewGuid():N}@example.com";
        var national = $"12{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}";
        using (var register = await SendAsync(HttpMethod.Post, "/api/identity/register/individual", null, new
        {
            email,
            phone = "0" + national,
            password = Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        }))
        {
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        }

        using var login = await SendAsync(HttpMethod.Post, "/api/identity/auth/login", null, new { identifier = email, password = Password, clientType = "mobile" });
        var body = await Json(login);
        Assert.True(login.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return (email, body.GetProperty("accessToken").GetString()!);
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
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
}
