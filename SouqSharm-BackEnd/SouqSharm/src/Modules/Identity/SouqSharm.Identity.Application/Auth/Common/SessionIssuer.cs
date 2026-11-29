using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;

namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>Creates sessions and token pairs. The caller saves (one SaveChanges covers user, session and token).</summary>
public sealed class SessionIssuer(
    ISessionRepository sessions,
    IRefreshTokenRepository refreshTokens,
    IAccessTokenIssuer accessTokens,
    ISessionValidator sessionValidator,
    AuthSettings settings)
{
    public async Task<AuthResult> StartAsync(
        User user,
        ClientType clientType,
        ClientDevice device,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        // Cap active sessions: end the least recently used ones to make room for this device.
        var active = await sessions.ListActiveAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        foreach (var old in active.OrderBy(s => s.LastSeenAtUtc).Take(Math.Max(0, active.Count - settings.MaxActiveSessions + 1)))
        {
            old.Revoke(SessionRevokeReason.SessionLimit, now);
            sessionValidator.Forget(old.Id);
        }

        var session = UserSession.Start(user, clientType, device, now, settings.SessionLifetime);
        sessions.Add(session);
        return Issue(user, session, now);
    }

    /// <summary>New access token + new refresh token for an existing session (also used by rotation).</summary>
    public AuthResult Issue(User user, UserSession session, DateTimeOffset now, RefreshToken? replacing = null)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(session);

        var (token, hash) = RefreshTokenCodec.New();
        var refresh = RefreshToken.Issue(session, hash, now, settings.RefreshTokenLifetime);
        replacing?.MarkUsed(refresh, now);
        refreshTokens.Add(refresh);

        var access = accessTokens.Issue(user, session, now);
        return new AuthResult(
            session.Id.Value,
            session.ClientType,
            AccountSummary.From(user),
            access.Token,
            access.ExpiresAtUtc,
            token,
            refresh.ExpiresAtUtc);
    }
}
