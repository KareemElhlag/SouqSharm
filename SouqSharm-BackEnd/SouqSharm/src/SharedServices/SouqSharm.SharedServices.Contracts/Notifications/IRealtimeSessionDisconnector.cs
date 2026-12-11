namespace SouqSharm.SharedServices.Contracts.Notifications;

/// <summary>
/// Cuts the live realtime (SignalR) connections that were opened with one signed-in session, after that
/// session has been revoked. Rejecting <i>new</i> connections is authentication's job (the session check on
/// every token); this port exists for the connections that are already open, which authentication never
/// re-checks. Identity calls it from its <c>SessionRevoked</c> domain-event consumer, so every revoke path
/// (logout, logout everywhere, ending another device, password change/reset ending the other sessions,
/// stolen refresh token, account disabled, session limit, admin revoke) cuts the matching connections and
/// no other session of the same user. Implementations must be idempotent: delivery is at-least-once and a
/// session with no live connection is a no-op. A failure may throw so the outbox retries the event.
/// </summary>
public interface IRealtimeSessionDisconnector
{
    Task DisconnectSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);
}
