using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Contracts;

/// <summary>Mirror of the Identity account type, for other modules.</summary>
public enum AccountKind
{
    Individual = 1,
    Staff = 3,
    Merchant = 4,
}

public enum AccountState
{
    Active = 1,
    Suspended = 2,
    Closed = 3,
}

/// <summary>What another module may know about an account.</summary>
/// <param name="HasEmail">False for a merchant who signed up with a phone only.</param>
/// <param name="EmailConfirmed">The email (when there is one) was confirmed with a code.</param>
public sealed record AccountInfo(
    Guid UserId,
    AccountKind Kind,
    AccountState State,
    bool IsVerified,
    string DisplayName,
    string PreferredLanguage,
    bool HasEmail = true,
    bool EmailConfirmed = true)
{
    public bool IsActive => State == AccountState.Active;
}

/// <summary>Account lookups for other modules (Stores links merchants, Reviews and Commerce check customers).</summary>
public interface IAccountDirectory
{
    Task<AccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Suspends or reactivates an account on behalf of another module (Stores "suspend all"). The reason and the actor
/// are recorded on the account, and every session of the account ends.
/// </summary>
public interface IAccountSuspension
{
    Task<Result> SuspendAsync(Guid userId, string reason, Guid actorId, CancellationToken cancellationToken = default);

    Task<Result> ReactivateAsync(Guid userId, Guid actorId, CancellationToken cancellationToken = default);
}
