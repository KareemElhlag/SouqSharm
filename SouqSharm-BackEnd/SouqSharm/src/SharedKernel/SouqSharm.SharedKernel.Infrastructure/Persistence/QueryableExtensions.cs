using System.Linq.Expressions;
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

    /// <summary>
    /// Sorts by <paramref name="key"/> and then by <paramref name="tieBreaker"/> (a unique id), so rows with the same key keep
    /// one order across pages and a row is never shown twice or skipped.
    /// </summary>
    public static IOrderedQueryable<T> StableOrder<T, TKey, TId>(
        this IQueryable<T> query,
        Expression<Func<T, TKey>> key,
        Expression<Func<T, TId>> tieBreaker,
        bool descending = true)
    {
        ArgumentNullException.ThrowIfNull(query);
        return descending
            ? query.OrderByDescending(key).ThenByDescending(tieBreaker)
            : query.OrderBy(key).ThenBy(tieBreaker);
    }
}
