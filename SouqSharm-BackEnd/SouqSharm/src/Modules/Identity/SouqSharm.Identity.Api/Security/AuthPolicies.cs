namespace SouqSharm.Identity.Api.Security;

/// <summary>Authorization policies other modules use with [Authorize(Policy = …)].</summary>
public static class AuthPolicies
{
    /// <summary>Personal accounts (buy, request services, job seeking).</summary>
    public const string Individual = "account:individual";

    /// <summary>Store accounts (sell, offer services, rent).</summary>
    public const string Store = "account:store";

    /// <summary>Email or phone confirmed — required for anything involving money.</summary>
    public const string Verified = "account:verified";
}
