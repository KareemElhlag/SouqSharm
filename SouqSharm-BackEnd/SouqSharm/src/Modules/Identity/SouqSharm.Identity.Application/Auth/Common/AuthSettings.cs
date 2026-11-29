namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>Configuration section "Identity:Auth".</summary>
public sealed class AuthSettings
{
    public const string SectionName = "Identity:Auth";

    /// <summary>"iss" of every access token; resource servers accept only this issuer.</summary>
    public string Issuer { get; set; } = "https://api.souqsharm.com";

    /// <summary>"aud" of every access token.</summary>
    public string Audience { get; set; } = "souqsharm-api";

    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Sliding: each refresh gives a new token valid this long (never beyond the session's end).</summary>
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>Absolute session lifetime: after this the user types the password again.</summary>
    public int SessionMaxDays { get; set; } = 90;

    /// <summary>
    /// Two tabs refreshing at the same moment send the same token. Inside this window the second gets 409 (use the
    /// newest token); after it, a used token is treated as stolen and the session is revoked.
    /// </summary>
    public int RefreshReuseGraceSeconds { get; set; } = 30;

    /// <summary>Signing in on one more device ends the least recently used session.</summary>
    public int MaxActiveSessions { get; set; } = 10;

    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(AccessTokenMinutes);

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(RefreshTokenDays);

    public TimeSpan SessionLifetime => TimeSpan.FromDays(SessionMaxDays);

    public TimeSpan RefreshReuseGrace => TimeSpan.FromSeconds(RefreshReuseGraceSeconds);
}
