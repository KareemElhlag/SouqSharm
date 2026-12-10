namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>Identity's audit trail actions (docs/build/11-observability-and-audit.md).</summary>
public static class AuditActions
{
    public const string LoginSucceeded = "identity.login.succeeded";
    public const string LoginFailed = "identity.login.failed";
    public const string LoginLockedOut = "identity.login.locked_out";
    public const string LoginRefusedLocked = "identity.login.refused_locked";
    public const string PasswordChanged = "identity.password.changed";
    public const string PasswordReset = "identity.password.reset";
    public const string SessionRevoked = "identity.session.revoked";
    public const string RefreshTokenReused = "identity.session.refresh_token_reused";
    public const string UserSuspended = "identity.user.suspended";
    public const string UserRestored = "identity.user.restored";
    public const string UserClosed = "identity.user.closed";
    public const string ProfileUpdated = "identity.profile.updated";
    public const string StaffTerminated = "identity.staff.terminated";
    public const string StaffReactivated = "identity.staff.reactivated";
}
