using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Realtime;

namespace SouqSharm.SharedServices.NotificationCenter.Api.Realtime;

/// <summary>
/// The realtime notifications hub (<c>/hubs/notifications</c>, see HubAccessToken). Server-to-client only:
/// it deliberately has <b>no client-callable methods</b>, so a connected client cannot broadcast, cannot
/// subscribe to anyone else, and cannot pass a user id — identity comes only from the validated JWT
/// (the <c>sub</c> claim, via <see cref="SubClaimUserIdProvider"/>), and the server pushes each saved
/// notification to <c>Clients.User(owner)</c> and nobody else. Unauthenticated connections are rejected
/// at negotiate, and so is a token whose session was revoked. Every live connection is registered under
/// its session id (<c>sid</c> claim) so revoking that session aborts exactly its connections
/// (<see cref="SignalRSessionDisconnector"/>); the user's other sessions stay connected.
/// Contract for the future web/mobile client: docs/build/adr/0015-signalr-realtime-notifications.md.
/// </summary>
[Authorize]
public sealed class NotificationsHub(SessionConnectionRegistry connections) : Hub
{
    /// <summary>The one client event: a notification was saved for you. Payload: <see cref="NotificationPushMessage"/>.</summary>
    public const string NotificationReceivedMethod = "notificationReceived";

    public override Task OnConnectedAsync()
    {
        // Authentication already required a live session behind the sid claim; a missing one here means
        // the token shape changed under us, and an untracked connection could never be cut on revoke.
        if (!Guid.TryParse(Context.User?.FindFirst(SouqClaimTypes.SessionId)?.Value, out var sessionId))
        {
            Context.Abort();
            return Task.CompletedTask;
        }

        var context = Context;
        if (!connections.TryRegister(sessionId, context.ConnectionId, context.Abort))
        {
            // The session was revoked while this connection was authenticating.
            context.Abort();
            return Task.CompletedTask;
        }

        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (Guid.TryParse(Context.User?.FindFirst(SouqClaimTypes.SessionId)?.Value, out var sessionId))
        {
            connections.Unregister(sessionId, Context.ConnectionId);
        }

        return base.OnDisconnectedAsync(exception);
    }
}

/// <summary>
/// What the client receives on <see cref="NotificationsHub.NotificationReceivedMethod"/> — the same shape as one
/// inbox item from <c>GET /api/notifications</c> (<c>id, type, title, body, data, createdAtUtc, readAtUtc</c>),
/// so the client can prepend it to the list it already renders. <c>type</c> is the template key
/// (e.g. <c>COM.Order.Requested</c>); title/body are rendered in the user's language, exactly as saved;
/// <c>data</c> is the optional client JSON (entity reference/link) and is null until a producer fills it;
/// a fresh push always has <c>readAtUtc = null</c>. No recipient id or personal data is included.
/// </summary>
public sealed record NotificationPushMessage(
    Guid Id,
    string Type,
    string Title,
    string Body,
    string? Data,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);
