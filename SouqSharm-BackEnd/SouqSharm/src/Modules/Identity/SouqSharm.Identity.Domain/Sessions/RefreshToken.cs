using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Sessions;

/// <summary>
/// One refresh token of a session. Only its SHA-256 hash is stored (a database leak gives no usable token).
/// Single use: refreshing marks it used and issues the next one (rotation). A used token coming back means
/// it was copied — the whole session is revoked.
/// </summary>
public sealed class RefreshToken : Entity<Guid>
{
    private RefreshToken(Guid id, SessionId sessionId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt)
        : base(id)
    {
        SessionId = sessionId;
        TokenHash = tokenHash;
        IssuedAtUtc = now;
        ExpiresAtUtc = expiresAt;
    }

    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    public SessionId SessionId { get; private set; }

    public string TokenHash { get; private set; }

    public DateTimeOffset IssuedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? UsedAtUtc { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public bool IsUsed => UsedAtUtc is not null;

    /// <summary>Expires after <paramref name="lifetime"/> (sliding) but never after the session itself.</summary>
    public static RefreshToken Issue(UserSession session, string tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        var expires = now + lifetime;
        if (expires > session.ExpiresAtUtc)
        {
            expires = session.ExpiresAtUtc;
        }

        return new RefreshToken(Guid.CreateVersion7(), session.Id, tokenHash, now, expires);
    }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAtUtc;

    public void MarkUsed(RefreshToken replacement, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        UsedAtUtc = now;
        ReplacedByTokenId = replacement.Id;
    }
}
