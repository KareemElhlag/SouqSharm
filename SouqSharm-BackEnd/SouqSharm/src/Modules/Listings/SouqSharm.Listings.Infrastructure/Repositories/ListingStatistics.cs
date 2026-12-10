using Microsoft.EntityFrameworkCore;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Infrastructure.Repositories;

/// <summary>
/// Dashboard counts. Per store they run on the (store_id, is_archived) index; the team's pending counts scan the
/// approval state (no index yet; fine at today's sizes, see the report).
/// </summary>
internal sealed class ListingStatistics(ListingsDbContext context) : IListingStatistics
{
    public async Task<ListingTeamCounts> TeamAsync(CancellationToken cancellationToken = default)
    {
        var products = await context.Products.AsNoTracking()
            .CountAsync(p => !p.IsArchived && p.Approval.State == ApprovalState.Pending, cancellationToken).ConfigureAwait(false);
        var offers = await context.Offers.AsNoTracking()
            .CountAsync(o => !o.IsCancelled && o.Approval.State == ApprovalState.Pending, cancellationToken).ConfigureAwait(false);
        return new ListingTeamCounts(products, offers);
    }

    public async Task<ListingStoreCounts> StoreAsync(Guid storeId, CancellationToken cancellationToken = default)
    {
        var products = context.Products.AsNoTracking().Where(p => p.StoreId == storeId);
        var byState = await products.Where(p => !p.IsArchived)
            .GroupBy(p => p.Approval.State)
            .Select(g => new { State = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var archived = await products.CountAsync(p => p.IsArchived, cancellationToken).ConfigureAwait(false);

        // Total stock: the variants' stock when the product has variants, otherwise its base stock.
        var outOfStock = await products
            .CountAsync(p => !p.IsArchived && (p.Variants.Any() ? p.Variants.Sum(v => v.Stock) : p.BaseStock) == 0, cancellationToken)
            .ConfigureAwait(false);
        var offers = await context.Offers.AsNoTracking()
            .CountAsync(o => o.StoreId == storeId && !o.IsCancelled && o.Approval.State == ApprovalState.Pending, cancellationToken).ConfigureAwait(false);

        var states = Enum.GetValues<ApprovalState>().ToDictionary(
            s => s.ToString(), s => byState.FirstOrDefault(x => x.State == s)?.Count ?? 0, StringComparer.Ordinal);
        states["Archived"] = archived;
        return new ListingStoreCounts(states, outOfStock, offers);
    }

    public async Task<PagedList<StoreProductCounts>> ProductsByStoreAsync(PageRequest page, CancellationToken cancellationToken = default)
    {
        // One page of stores (those with products), then their counts by archived flag and approval state.
        var stores = await context.Products.AsNoTracking()
            .Select(p => p.StoreId)
            .Distinct()
            .OrderBy(id => id)
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);
        var ids = stores.Items.ToList();
        var rows = await context.Products.AsNoTracking()
            .Where(p => ids.Contains(p.StoreId))
            .GroupBy(p => new { p.StoreId, p.IsArchived, p.Approval.State })
            .Select(g => new { g.Key.StoreId, g.Key.IsArchived, g.Key.State, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int Of(Guid storeId, ApprovalState state) =>
            rows.Where(r => r.StoreId == storeId && !r.IsArchived && r.State == state).Sum(r => r.Count);

        return stores.Map(id => new StoreProductCounts(
            id,
            Of(id, ApprovalState.Pending),
            Of(id, ApprovalState.Approved),
            Of(id, ApprovalState.Rejected),
            rows.Where(r => r.StoreId == id && r.IsArchived).Sum(r => r.Count),
            rows.Where(r => r.StoreId == id).Sum(r => r.Count)));
    }
}
