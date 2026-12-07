using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Contracts;

/// <summary>A merchant account as the team sees it when linking merchants to stores.</summary>
/// <param name="Email">Null for a merchant who signed up with a phone only.</param>
/// <param name="EmailConfirmed">The email (when there is one) was confirmed with a code.</param>
public sealed record MerchantAccount(
    Guid UserId,
    string DisplayName,
    string? Email,
    string? Phone,
    AccountState State,
    bool EmailConfirmed,
    DateTimeOffset CreatedAtUtc)
{
    /// <summary>The account checks Stores makes before linking: active, and its email confirmed when it has one.</summary>
    public bool PassesLinkChecks => State == AccountState.Active && (Email is null || EmailConfirmed);
}

/// <summary>Merchant search for Stores (GET /api/admin/merchants).</summary>
public interface IMerchantSearch
{
    /// <summary>
    /// Live merchant accounts, newest first, matching <paramref name="search"/> (email, phone or name) and leaving out
    /// <paramref name="excludeUserIds"/> (e.g. merchants already linked to a store), so pages stay full and counts exact.
    /// </summary>
    Task<PagedList<MerchantAccount>> SearchAsync(
        string? search,
        IReadOnlyCollection<Guid> excludeUserIds,
        PageRequest page,
        CancellationToken cancellationToken = default);
}

/// <summary>The store a merchant account owns, as Identity may know it.</summary>
/// <param name="Status">Draft, Active, Suspended or Closed.</param>
public sealed record OwnedStore(Guid StoreId, string StoreNumber, string Status)
{
    public bool IsActive => Status == "Active";

    public bool IsClosed => Status == "Closed";
}

/// <summary>
/// Store actions Identity needs for user management, answered by the Stores module (Identity never references
/// Stores). Suspending a merchant whose store is live goes through the same store-and-owner suspension as
/// POST /api/admin/stores/{id}/suspend-with-owner, so the rule lives in one place.
/// </summary>
public interface IOwnedStoreActions
{
    Task<OwnedStore?> FindByOwnerAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Suspends the store and its owner's account together (both or neither); the owner's sessions end.</summary>
    Task<Result> SuspendStoreAndOwnerAsync(Guid storeId, string reason, Guid actorId, CancellationToken cancellationToken = default);
}
