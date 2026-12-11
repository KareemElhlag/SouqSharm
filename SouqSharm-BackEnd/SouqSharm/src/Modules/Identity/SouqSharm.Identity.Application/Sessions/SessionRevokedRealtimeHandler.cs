using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Identity.Application.Sessions;

/// <summary>
/// A revoked session also loses its already-open realtime connections (ADR-0015). This consumer is the one
/// choke point for that: <see cref="UserSession.Revoke"/> raises <see cref="SessionRevoked"/> on every
/// revoke path, the transactional outbox delivers it after the revoke commits, and the disconnector aborts
/// exactly the connections opened with that session id (<c>sid</c>) — the user's other sessions keep theirs.
/// No notification is sent for this event (ADR-0014: it stays silent in the inbox); this is enforcement, not
/// a notice. Idempotent by construction, so at-least-once redelivery is harmless; a disconnector failure
/// propagates so the outbox retries instead of leaving a revoked session connected.
/// </summary>
internal sealed class SessionRevokedRealtimeHandler(IRealtimeSessionDisconnector disconnector)
    : IDomainEventHandler<SessionRevoked>
{
    public Task HandleAsync(SessionRevoked domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return disconnector.DisconnectSessionAsync(domainEvent.SessionId.Value, cancellationToken);
    }
}
