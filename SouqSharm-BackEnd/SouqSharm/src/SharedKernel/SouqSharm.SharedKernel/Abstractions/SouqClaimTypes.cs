namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Claim names inside SouqSharm access tokens (JWT, RFC 7519 / RFC 9068 names where one exists).
/// One list for the issuer (Identity) and every reader (ICurrentUser, policies, other modules).
/// </summary>
public static class SouqClaimTypes
{
    /// <summary>User id (Guid).</summary>
    public const string Subject = "sub";

    /// <summary>Session id: logout / revoke kills the token immediately through this.</summary>
    public const string SessionId = "sid";

    public const string TokenId = "jti";

    /// <summary>"individual", "store", "staff" or "merchant".</summary>
    public const string AccountType = "account_type";

    /// <summary>Store number (SS-…), stores only.</summary>
    public const string StoreNumber = "store_number";

    /// <summary>"true" when the email or phone is confirmed.</summary>
    public const string Verified = "verified";

    /// <summary>Preferred language ISO code (ar/en/ru).</summary>
    public const string Language = "lang";

    /// <summary>Authentication methods (RFC 8176), e.g. ["pwd"].</summary>
    public const string AuthenticationMethods = "amr";

    /// <summary>When the user actually typed the password (unix seconds); refreshes keep the original time.</summary>
    public const string AuthenticationTime = "auth_time";

    public const string AccountTypeIndividual = "individual";

    public const string AccountTypeStore = "store";

    public const string AccountTypeStaff = "staff";

    public const string AccountTypeMerchant = "merchant";
}
