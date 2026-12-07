namespace SouqSharm.Bookables.Contracts;

/// <summary>Team dashboard: activities, courses and services waiting for review, and booking requests still Requested.</summary>
public sealed record BookableTeamCounts(int PendingBookables, int RequestedBookings);

/// <param name="ByState">Pending, Approved, Rejected and Archived (activities, courses and services together).</param>
/// <param name="RequestedBookings">The store's booking requests still Requested.</param>
public sealed record BookableStoreCounts(IReadOnlyDictionary<string, int> ByState, int RequestedBookings);

/// <summary>Bookable numbers for the dashboards (counts only).</summary>
public interface IBookableStatistics
{
    Task<BookableTeamCounts> TeamAsync(CancellationToken cancellationToken = default);

    Task<BookableStoreCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default);
}
