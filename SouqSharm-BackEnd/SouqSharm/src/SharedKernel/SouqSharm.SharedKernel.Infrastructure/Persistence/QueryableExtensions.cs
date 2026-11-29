using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public static class QueryableExtensions
{
    /// <summary>Runs COUNT + one page query. Apply a sort first (SortMap) so pages are stable.</summary>
    public static async Task<PagedList<T>> ToPagedListAsync<T>(
        this IQueryable<T> query,
        PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedList<T>(items, page, total);
    }
}
