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

/// <summary>
/// Mirror of the store capabilities (same names and values as the Stores domain flags): what a store may publish.
/// Products are in Listings; Services, Activities and Courses in Bookables.
/// </summary>
[Flags]
public enum PublishCapabilities
{
    None = 0,
    Products = 1,
    Services = 2,
    Activities = 4,
    Trips = 8,
    Hotels = 16,
    Restaurants = 32,
    Courses = 64,
}

/// <summary>What another module may know about a store.</summary>
/// <param name="Name">The approved store name; null while the first profile waits for approval.</param>
/// <param name="CanSellProducts">Active and holds the Products capability.</param>
/// <param name="Capabilities">Every capability the store holds (whatever its state); use <see cref="CanPublish"/>.</param>
public sealed record StoreInfo(
    Guid StoreId,
    string StoreNumber,
    LocalizedText? Name,
    StoreState State,
    bool CanSellProducts,
    string CurrencyCode,
    bool Allows360Media,
    Guid? OwnerUserId,
    PublishCapabilities Capabilities = PublishCapabilities.None)
{
    public bool IsActive => State == StoreState.Active;

    /// <summary>Active and holds every flag of <paramref name="required"/> (at least one asked for).</summary>
    public bool CanPublish(PublishCapabilities required) =>
        IsActive && required != PublishCapabilities.None && (Capabilities & required) == required;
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
/// For catalog queries in other modules: the stores whose items must not show (not Active, or without the
/// capability). Small compared to all stores, so callers exclude these ids inside their own query and keep
/// full pages and exact counts.
/// </summary>
public interface IStoreSellingIndex
{
    /// <summary>Products: same as <see cref="ListStoresThatCannotPublishAsync"/> with <see cref="PublishCapabilities.Products"/>.</summary>
    Task<IReadOnlyCollection<Guid>> ListStoresThatCannotSellAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores that are not Active or do not hold <paramref name="capability"/>.</summary>
    Task<IReadOnlyCollection<Guid>> ListStoresThatCannotPublishAsync(PublishCapabilities capability, CancellationToken cancellationToken = default);
}
