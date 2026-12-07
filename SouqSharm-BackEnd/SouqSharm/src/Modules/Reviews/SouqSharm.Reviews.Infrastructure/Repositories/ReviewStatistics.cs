using Microsoft.EntityFrameworkCore;
using SouqSharm.Reviews.Contracts;
using SouqSharm.Reviews.Infrastructure.Persistence;

namespace SouqSharm.Reviews.Infrastructure.Repositories;

/// <summary>Dashboard counts on the (store_id, created_at) index; removed reviews do not count.</summary>
internal sealed class ReviewStatistics(ReviewsDbContext context) : IReviewStatistics
{
    public async Task<StoreReviewCounts> StoreAsync(Guid storeId, DateTimeOffset sinceUtc, CancellationToken cancellationToken = default)
    {
        var reviews = context.Reviews.AsNoTracking().Where(r => r.StoreId == storeId && !r.IsRemoved);
        var recent = await reviews.CountAsync(r => r.CreatedAtUtc >= sinceUtc, cancellationToken).ConfigureAwait(false);
        var total = await reviews.CountAsync(cancellationToken).ConfigureAwait(false);
        return new StoreReviewCounts(recent, total);
    }
}
