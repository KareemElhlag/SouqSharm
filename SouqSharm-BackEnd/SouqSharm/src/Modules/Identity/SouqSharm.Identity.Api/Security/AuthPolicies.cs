namespace SouqSharm.Identity.Api.Security;

/// <summary>Authorization policies other modules use with [Authorize(Policy = …)].</summary>
public static class AuthPolicies
{
    /// <summary>Personal accounts (buy, request services, job seeking).</summary>
    public const string Individual = "account:individual";

    /// <summary>Merchant accounts (run one store in the Stores module once the team links them).</summary>
    public const string Merchant = "account:merchant";

    /// <summary>Email or phone confirmed — required for anything involving money.</summary>
    public const string Verified = "account:verified";

    /// <summary>Internal team (any permission). Endpoints that need a specific one use [RequirePermission].</summary>
    public const string Staff = "account:staff";
}
