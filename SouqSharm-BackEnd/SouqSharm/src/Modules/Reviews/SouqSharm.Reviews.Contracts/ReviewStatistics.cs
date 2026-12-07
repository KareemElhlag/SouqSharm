namespace SouqSharm.Reviews.Contracts;

/// <param name="New">Reviews written since the given moment (not removed) on the store and its listings.</param>
/// <param name="Total">All reviews that count (not removed) on the store and its listings.</param>
public sealed record StoreReviewCounts(int New, int Total);

/// <summary>Review numbers for the dashboards (counts only).</summary>
public interface IReviewStatistics
{
    Task<StoreReviewCounts> StoreAsync(Guid storeId, DateTimeOffset sinceUtc, CancellationToken cancellationToken = default);
}
