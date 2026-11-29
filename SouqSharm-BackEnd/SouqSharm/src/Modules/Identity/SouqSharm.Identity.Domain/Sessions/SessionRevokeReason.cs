namespace SouqSharm.Identity.Domain.Sessions;

public enum SessionRevokeReason
{
    Logout = 1,
    LogoutAll = 2,

    /// <summary>The user ended it from the sessions list (another device).</summary>
    RevokedByUser = 3,

    /// <summary>An already used refresh token came back: the token family is treated as stolen.</summary>
    RefreshTokenReused = 4,

    /// <summary>Password (security stamp) changed after the session started.</summary>
    SecurityStampChanged = 5,

    /// <summary>Account suspended or closed.</summary>
    AccountDisabled = 6,

    /// <summary>Too many active sessions: the oldest one is ended.</summary>
    SessionLimit = 7,

    AdminRevoked = 8,
}
