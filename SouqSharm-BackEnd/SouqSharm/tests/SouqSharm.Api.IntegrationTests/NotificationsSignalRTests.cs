using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// Realtime notifications (ADR-0015) on the real host with real JWTs: the owner is pushed the saved notification
/// over the hub, another signed-in user connected at the same time gets nothing, an anonymous connection is
/// rejected, and the query-string token that SignalR needs works on the hub path only — never on the REST API.
/// The trigger is a real password change, so the push travels the whole path: domain event → outbox consumer →
/// inbox row saved → commit → SignalR.
/// </summary>
public sealed class NotificationsSignalRTests(AuthApiFactory factory) : IClassFixture<AuthApiFactory>
{
    private const string Password = "Sharm-SignalR-2026!";
    private const string NewPassword = "Red-Sea-Hub-77";
    private static int _counter = 7000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Owner_IsPushedTheSavedNotification_AnotherConnectedUser_GetsNothing()
    {
        var (_, ownerToken) = await RegisterAndLoginAsync();
        var (_, strangerToken) = await RegisterAndLoginAsync();

        var ownerPush = new TaskCompletionSource<Push>(TaskCreationOptions.RunContinuationsAsynchronously);
        var strangerPush = new TaskCompletionSource<Push>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var owner = Connect(ownerToken, ownerPush);
        await using var stranger = Connect(strangerToken, strangerPush);
        await owner.StartAsync(Ct);
        await stranger.StartAsync(Ct);
        Assert.Equal(HubConnectionState.Connected, owner.State);
        Assert.Equal(HubConnectionState.Connected, stranger.State);

        using (var change = await SendAsync(HttpMethod.Post, "/api/identity/password/change", ownerToken,
                   new { currentPassword = Password, newPassword = NewPassword }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        var push = await ownerPush.Task.WaitAsync(TimeSpan.FromSeconds(20), Ct);
        Assert.Equal("ID.Password.Changed", push.Type);
        Assert.Equal("تم تغيير كلمة مرور حسابك في سوق شرم", push.Title);
        Assert.Null(push.ReadAtUtc);

        // The push names a row that is already in the owner's inbox (persist first, push second).
        using var list = await SendAsync(HttpMethod.Get, "/api/notifications", ownerToken);
        var items = (await Json(list)).GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(push.Id, items[0].GetProperty("id").GetGuid());

        // Isolation: the stranger was connected the whole time and received nothing.
        await Task.Delay(TimeSpan.FromSeconds(2), Ct);
        Assert.False(strangerPush.Task.IsCompleted, "Another user received the owner's notification push.");
    }


    /// <summary>
    /// Session revoke cuts the already-open connection (ADR-0015): two sessions of the same user are both
    /// connected and both pushed; ending session A from session B (the sessions-list revoke) closes A's
    /// connection, a later real push (password change via B) reaches B only, and a fresh connection with
    /// A's revoked token is rejected like any REST call with it. Session B is never disturbed.
    /// </summary>
    [Fact]
    public async Task RevokingOneSession_CutsItsLiveConnection_OtherSessionStaysConnected()
    {
        var (email, tokenA) = await RegisterAndLoginAsync();
        var tokenB = await LoginAsync(email);
        var userId = Guid.Parse(Claim(tokenA, "sub"));
        var sessionA = Guid.Parse(Claim(tokenA, "sid"));
        Assert.NotEqual(sessionA, Guid.Parse(Claim(tokenB, "sid")));

        var pushesA = new ConcurrentQueue<Push>();
        var pushesB = new ConcurrentQueue<Push>();
        var closedA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var connectionA = Connect(tokenA, pushesA.Enqueue, closedA);
        await using var connectionB = Connect(tokenB, pushesB.Enqueue, closed: null);
        await connectionA.StartAsync(Ct);
        await connectionB.StartAsync(Ct);

        // Both sessions are live: one saved notification is pushed to both connections of the owner.
        await NotifyAsync(userId);
        await WaitForCountAsync(pushesA, 1);
        await WaitForCountAsync(pushesB, 1);

        // End session A from session B. The SessionRevoked event (outbox, post-commit) must cut A's
        // already-open connection; B's connection is a different session and stays up.
        using (var end = await SendAsync(HttpMethod.Delete, $"/api/identity/sessions/{sessionA}", tokenB))
        {
            Assert.Equal(HttpStatusCode.NoContent, end.StatusCode);
        }

        await closedA.Task.WaitAsync(TimeSpan.FromSeconds(20), Ct);
        Assert.Equal(HubConnectionState.Disconnected, connectionA.State);
        Assert.Equal(HubConnectionState.Connected, connectionB.State);

        // A later real push (password change from the surviving session) reaches B only.
        using (var change = await SendAsync(HttpMethod.Post, "/api/identity/password/change", tokenB,
                   new { currentPassword = Password, newPassword = NewPassword }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        await WaitForCountAsync(pushesB, 2);
        await Task.Delay(TimeSpan.FromSeconds(2), Ct);
        Assert.Single(pushesA);

        // And the revoked token opens nothing new: hub negotiate and REST both refuse it.
        await using var reconnected = Connect(tokenA, new TaskCompletionSource<Push>());
        await Assert.ThrowsAnyAsync<Exception>(() => reconnected.StartAsync(Ct));
        Assert.NotEqual(HubConnectionState.Connected, reconnected.State);

        using var list = await SendAsync(HttpMethod.Get, "/api/notifications", tokenA);
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
    }

    [Fact]
    public async Task WithoutAToken_TheHubConnectionIsRejected()
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        await using var anonymous = Connect(token: null, new TaskCompletionSource<Push>());
        await Assert.ThrowsAnyAsync<Exception>(() => anonymous.StartAsync(Ct));
        Assert.NotEqual(HubConnectionState.Connected, anonymous.State);

        await using var garbage = Connect("not-a-real-token", new TaskCompletionSource<Push>());
        await Assert.ThrowsAnyAsync<Exception>(() => garbage.StartAsync(Ct));
        Assert.NotEqual(HubConnectionState.Connected, garbage.State);
    }

    [Fact]
    public async Task QueryStringToken_WorksOnTheHubPathOnly_NotOnTheRestApi()
    {
        var (_, token) = await RegisterAndLoginAsync();

        // The same valid token in the query string of a REST endpoint: still anonymous, still 401.
        using var response = await SendAsync(HttpMethod.Get, $"/api/notifications?access_token={token}", bearer: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private HubConnection Connect(string? token, TaskCompletionSource<Push> received) =>
        Connect(token, push => received.TrySetResult(push), closed: null);

    private HubConnection Connect(string? token, Action<Push> onPush, TaskCompletionSource? closed)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl("https://localhost/hubs/notifications", options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    // A browser SignalR client puts the access token in the WebSocket URL query
                    // (accessTokenFactory); do exactly that here, so the test proves the hub-path
                    // query-token authentication end to end.
                    var uri = context.Uri;
                    if (token is not null && !uri.Query.Contains("access_token=", StringComparison.Ordinal))
                    {
                        var separator = string.IsNullOrEmpty(uri.Query) ? "?" : "&";
                        uri = new Uri($"{uri}{separator}access_token={Uri.EscapeDataString(token)}");
                    }

                    return await factory.Server.CreateWebSocketClient().ConnectAsync(uri, cancellationToken);
                };
                if (token is not null)
                {
                    // What a browser client does (accessTokenFactory): the token rides the query string,
                    // because a WebSocket cannot carry an Authorization header.
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                }
            })
            .Build();
        connection.On<Push>("notificationReceived", onPush);
        if (closed is not null)
        {
            connection.Closed += _ =>
            {
                closed.TrySetResult();
                return Task.CompletedTask;
            };
        }

        return connection;
    }

    /// <summary>The documented push payload (ADR-0015): same shape as one inbox item.</summary>
    private sealed record Push(
        Guid Id, string Type, string Title, string Body, string? Data,
        DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc);


    private async Task<string> LoginAsync(string email)
    {
        using var login = await SendAsync(HttpMethod.Post, "/api/identity/auth/login", null,
            new { identifier = email, password = Password, clientType = "mobile" });
        var body = await Json(login);
        Assert.True(login.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return body.GetProperty("accessToken").GetString()!;
    }

    /// <summary>Saves one notification for the user through the real service, so the hub push that follows
    /// is the production persist-then-push path (the domain-event trigger is covered by the test above).</summary>
    private async Task NotifyAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var result = await notifications.NotifyAsync(
            new NotificationRequest(
                userId,
                "ID.Password.Changed",
                new Dictionary<string, string> { ["time"] = "2026-12-11 10:00" }),
            Ct);
        Assert.True(result.IsSuccess);
    }

    private static async Task WaitForCountAsync(ConcurrentQueue<Push> pushes, int count)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (pushes.Count < count && DateTime.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), Ct);
        }

        Assert.True(pushes.Count >= count, $"Expected {count} push(es), got {pushes.Count}.");
    }

    /// <summary>One claim out of the JWT payload (sub/sid), without validating: the server already did.</summary>
    private static string Claim(string token, string name)
    {
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
        return document.RootElement.GetProperty(name).GetString()!;
    }

    private async Task<(string Email, string AccessToken)> RegisterAndLoginAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        var email = $"hub{n}.{Guid.NewGuid():N}@example.com";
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

        using var login = await SendAsync(HttpMethod.Post, "/api/identity/auth/login", null,
            new { identifier = email, password = Password, clientType = "mobile" });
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

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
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
