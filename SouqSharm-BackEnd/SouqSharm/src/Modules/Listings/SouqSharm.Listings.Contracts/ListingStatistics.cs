namespace SouqSharm.Listings.Contracts;

/// <summary>Team dashboard: products and offers waiting for review.</summary>
public sealed record ListingTeamCounts(int PendingProducts, int PendingOffers);

/// <param name="ProductsByState">Pending, Approved, Rejected and Archived.</param>
/// <param name="OutOfStock">Products (not archived) whose total stock is 0.</param>
/// <param name="PendingOffers">The store's offers waiting for review.</param>
public sealed record ListingStoreCounts(IReadOnlyDictionary<string, int> ProductsByState, int OutOfStock, int PendingOffers);

/// <summary>Listing numbers for the dashboards (counts only).</summary>
public interface IListingStatistics
{
    Task<ListingTeamCounts> TeamAsync(CancellationToken cancellationToken = default);

    Task<ListingStoreCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default);
}
