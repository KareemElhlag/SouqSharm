namespace SouqSharm.Stores.Contracts;

/// <summary>Team dashboard: what waits for review and how many stores are in each state (Draft, Active, Suspended, Closed).</summary>
public sealed record StoreTeamCounts(int PendingProfileEdits, int PendingMedia, IReadOnlyDictionary<string, int> ByStatus);

/// <summary>Merchant dashboard: what of the merchant's own store waits for the team.</summary>
public sealed record StoreOwnCounts(bool HasPendingProfileEdit, int PendingMedia);

/// <summary>Store numbers for the dashboards (counts only).</summary>
public interface IStoreStatistics
{
    Task<StoreTeamCounts> TeamAsync(CancellationToken cancellationToken = default);

    Task<StoreOwnCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default);
}
