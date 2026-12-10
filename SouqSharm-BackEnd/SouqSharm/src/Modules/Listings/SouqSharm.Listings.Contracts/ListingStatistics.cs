using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Contracts;

/// <summary>Team dashboard: products and offers waiting for review.</summary>
public sealed record ListingTeamCounts(int PendingProducts, int PendingOffers);

/// <param name="ProductsByState">Pending, Approved, Rejected and Archived.</param>
/// <param name="OutOfStock">Products (not archived) whose total stock is 0.</param>
/// <param name="PendingOffers">The store's offers waiting for review.</param>
public sealed record ListingStoreCounts(IReadOnlyDictionary<string, int> ProductsByState, int OutOfStock, int PendingOffers);

/// <summary>One store's products by state (Pending, Approved, Rejected: not archived; Archived: any state).</summary>
public sealed record StoreProductCounts(Guid StoreId, int Pending, int Approved, int Rejected, int Archived, int Total);

/// <summary>Listing numbers for the dashboards (counts only).</summary>
public interface IListingStatistics
{
    Task<ListingTeamCounts> TeamAsync(CancellationToken cancellationToken = default);

    Task<ListingStoreCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default);

    /// <summary>Product counts grouped by store and state, one page of stores (stores with at least one product), by store id.</summary>
    Task<PagedList<StoreProductCounts>> ProductsByStoreAsync(PageRequest page, CancellationToken cancellationToken = default);
}
