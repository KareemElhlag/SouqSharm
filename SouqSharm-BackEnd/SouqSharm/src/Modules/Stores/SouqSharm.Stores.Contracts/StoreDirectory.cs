using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Stores.Contracts;

/// <summary>Mirror of the store status, for other modules.</summary>
public enum StoreState
{
    Draft = 1,
    Active = 2,
    Suspended = 3,
    Closed = 4,
}

/// <summary>What another module may know about a store.</summary>
/// <param name="Name">The approved store name; null while the first profile waits for approval.</param>
/// <param name="CanSellProducts">Active and holds the Products capability.</param>
public sealed record StoreInfo(
    Guid StoreId,
    string StoreNumber,
    LocalizedText? Name,
    StoreState State,
    bool CanSellProducts,
    string CurrencyCode,
    bool Allows360Media,
    Guid? OwnerUserId)
{
    public bool IsActive => State == StoreState.Active;
}

/// <summary>Store lookups for Listings, Reviews and Commerce (synchronous until integration events exist).</summary>
public interface IStoreDirectory
{
    Task<StoreInfo?> GetAsync(Guid storeId, CancellationToken cancellationToken = default);

    /// <summary>The store linked to a merchant account (one merchant, one store), if any.</summary>
    Task<StoreInfo?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoreInfo>> GetManyAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default);
}

/// <summary>
/// For catalog queries in other modules: the stores whose products must not show (not Active, or without the
/// Products capability). Small compared to all stores, so callers exclude these ids inside their own query and keep
/// full pages and exact counts.
/// </summary>
public interface IStoreSellingIndex
{
    Task<IReadOnlyCollection<Guid>> ListStoresThatCannotSellAsync(CancellationToken cancellationToken = default);
}
