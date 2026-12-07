namespace SouqSharm.Commerce.Contracts;

/// <summary>Purchase request numbers for the dashboards (counts only).</summary>
public interface IOrderStatistics
{
    /// <summary>All purchase requests still Requested (team).</summary>
    Task<int> RequestedAsync(CancellationToken cancellationToken = default);

    /// <summary>The store's purchase requests still Requested (merchant).</summary>
    Task<int> RequestedForStoreAsync(Guid storeId, CancellationToken cancellationToken = default);
}
