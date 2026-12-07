using Microsoft.EntityFrameworkCore;
using SouqSharm.Bookables.Contracts;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Bookables.Infrastructure.Repositories;

/// <summary>
/// Dashboard counts. Bookings use the (status, created_at) and (store_id, created_at) indexes; bookables per store the
/// (store_id, kind) index; the team's pending count scans the approval state (no index yet, see the report).
/// </summary>
internal sealed class BookableStatistics(BookablesDbContext context) : IBookableStatistics
{
    public async Task<BookableTeamCounts> TeamAsync(CancellationToken cancellationToken = default)
    {
        var pending = await context.Bookables.AsNoTracking()
            .CountAsync(b => !b.IsArchived && b.Approval.State == ApprovalState.Pending, cancellationToken).ConfigureAwait(false);
        var requested = await context.Bookings.AsNoTracking()
            .CountAsync(b => b.Status == BookingStatus.Requested, cancellationToken).ConfigureAwait(false);
        return new BookableTeamCounts(pending, requested);
    }

    public async Task<BookableStoreCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default)
    {
        var bookables = context.Bookables.AsNoTracking().Where(b => b.StoreId == storeId);
        var byState = await bookables.Where(b => !b.IsArchived)
            .GroupBy(b => b.Approval.State)
            .Select(g => new { State = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var archived = await bookables.CountAsync(b => b.IsArchived, cancellationToken).ConfigureAwait(false);
        var requested = await context.Bookings.AsNoTracking()
            .CountAsync(b => b.StoreId == storeId && b.Status == BookingStatus.Requested, cancellationToken).ConfigureAwait(false);

        var states = Enum.GetValues<ApprovalState>().ToDictionary(
            s => s.ToString(), s => byState.FirstOrDefault(x => x.State == s)?.Count ?? 0, StringComparer.Ordinal);
        states["Archived"] = archived;
        return new BookableStoreCounts(states, requested);
    }
}
