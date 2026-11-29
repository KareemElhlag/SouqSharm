using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;

namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>Signs short-lived access tokens (JWT, ES256) for a user's session.</summary>
public interface IAccessTokenIssuer
{
    IssuedAccessToken Issue(User user, UserSession session, DateTimeOffset now);
}

public sealed record IssuedAccessToken(string Token, string TokenId, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Is the session behind an access token still alive? Checked on every authenticated request (short cache),
/// so logout, "log out everywhere" and stolen-token detection take effect immediately, not when the token expires.
/// </summary>
public interface ISessionValidator
{
    Task<bool> IsActiveAsync(SessionId sessionId, UserId userId, CancellationToken cancellationToken = default);

    /// <summary>Drop the cached answer after a revoke (this server sees the change at once).</summary>
    void Forget(SessionId sessionId);
}
