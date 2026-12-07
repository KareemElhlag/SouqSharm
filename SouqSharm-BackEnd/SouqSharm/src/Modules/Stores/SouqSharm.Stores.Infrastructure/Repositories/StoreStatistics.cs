using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Stores;
using SouqSharm.Stores.Infrastructure.Persistence;

namespace SouqSharm.Stores.Infrastructure.Repositories;

/// <summary>Dashboard counts (stores are few: these run on the status index and the store rows).</summary>
internal sealed class StoreStatistics(StoresDbContext context) : IStoreStatistics
{
    public async Task<StoreTeamCounts> TeamAsync(CancellationToken cancellationToken = default)
    {
        var stores = context.Stores.AsNoTracking().Where(s => s.Status != StoreStatus.Closed);
        var edits = await stores.SelectMany(s => s.ProfileRevisions.Where(r => r.Approval.State == ApprovalState.Pending))
            .CountAsync(cancellationToken).ConfigureAwait(false);
        var media = await stores.SelectMany(s => s.Media.Where(m => m.Approval.State == ApprovalState.Pending))
            .CountAsync(cancellationToken).ConfigureAwait(false);
        var byStatus = await context.Stores.AsNoTracking()
            .GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new StoreTeamCounts(
            edits,
            media,
            Enum.GetValues<StoreStatus>().ToDictionary(s => s.ToString(), s => byStatus.FirstOrDefault(x => x.Status == s)?.Count ?? 0, StringComparer.Ordinal));
    }

    public async Task<StoreOwnCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default)
    {
        var id = new StoreId(storeId);
        var counts = await context.Stores.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new
            {
                Edit = s.ProfileRevisions.Any(r => r.Approval.State == ApprovalState.Pending),
                Media = s.Media.Count(m => m.Approval.State == ApprovalState.Pending),
            })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return new StoreOwnCounts(counts?.Edit ?? false, counts?.Media ?? 0);
    }
}
