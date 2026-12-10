using Microsoft.EntityFrameworkCore;
using SouqSharm.Reviews.Application.Abstractions;
using SouqSharm.Reviews.Domain.Reviews;
using SouqSharm.Reviews.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Reviews.Infrastructure.Repositories;

internal sealed class ReviewRepository(ReviewsDbContext context)
    : EfRepository<ReviewsDbContext, Review, ReviewId>(context), IReviewRepository
{
    public Task<Review?> FindAsync(ReviewTarget target, Guid targetId, Guid customerId, CancellationToken cancellationToken = default) =>
        Set.FirstOrDefaultAsync(r => r.Target == target && r.TargetId == targetId && r.CustomerId == customerId, cancellationToken);
}

/// <summary>
/// One INSERT … ON CONFLICT DO UPDATE per change: parallel reviews never lose an update (no read-modify-write).
/// Runs on the context's connection, inside the caller's transaction.
/// </summary>
internal sealed class RatingSummaries(ReviewsDbContext context) : IRatingSummaries
{
    private const string Upsert =
        "INSERT INTO reviews.rating_summaries (target, target_id, count, sum) VALUES ({0}, {1}, {2}, {3}) " +
        "ON CONFLICT (target, target_id) DO UPDATE SET count = rating_summaries.count + EXCLUDED.count, sum = rating_summaries.sum + EXCLUDED.sum";

    public Task ApplyAsync(ReviewTarget target, Guid targetId, int countDelta, int sumDelta, CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlRawAsync(Upsert, [target.ToString(), targetId, countDelta, sumDelta], cancellationToken);

    public async Task<RatingSummary> GetAsync(ReviewTarget target, Guid targetId, CancellationToken cancellationToken = default)
    {
        var name = target.ToString();
        var row = await context.RatingSummaries.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Target == name && r.TargetId == targetId, cancellationToken)
            .ConfigureAwait(false);
        return row is null ? new RatingSummary(0, 0) : new RatingSummary(row.Count, row.Sum);
    }
}

internal sealed class ReviewQueries(ReviewsDbContext context) : IReviewQueries
{
    public Task<PagedList<ReviewItem>> ListForTargetAsync(ReviewTarget target, Guid targetId, PageRequest page, CancellationToken cancellationToken = default) =>
        Page(context.Reviews.Where(r => r.Target == target && r.TargetId == targetId && !r.IsRemoved), page, cancellationToken);

    public Task<PagedList<ReviewItem>> ListForStoreAsync(Guid storeId, PageRequest page, CancellationToken cancellationToken = default) =>
        Page(context.Reviews.Where(r => r.StoreId == storeId), page, cancellationToken);

    public Task<PagedList<ReviewItem>> ListAllAsync(Guid? storeId, ReviewTarget? target, bool? removed, string? search, PageRequest page, CancellationToken cancellationToken = default)
    {
        var query = context.Reviews.AsQueryable();
        if (storeId is { } store)
        {
            query = query.Where(r => r.StoreId == store);
        }

        if (target is { } kind)
        {
            query = query.Where(r => r.Target == kind);
        }

        if (removed is { } isRemoved)
        {
            query = query.Where(r => r.IsRemoved == isRemoved);
        }

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = SearchText.ContainsPattern(search);
            query = query.Where(r => r.Comment != null && EF.Functions.ILike(r.Comment, pattern));
        }

        return Page(query, page, cancellationToken);
    }

    private static Task<PagedList<ReviewItem>> Page(IQueryable<Review> query, PageRequest page, CancellationToken cancellationToken) =>
        query.AsNoTracking()
            .StableOrder(r => r.CreatedAtUtc, r => r.Id)
            .Select(r => new ReviewItem(
                r.Id.Value,
                r.Target.ToString(),
                r.TargetId,
                r.CustomerId,
                string.Empty,
                r.Rating,
                r.Comment,
                r.CreatedAtUtc,
                r.EditedAtUtc,
                r.IsRemoved,
                r.RemovedReason,
                r.StoreId))
            .ToPagedListAsync(page, cancellationToken);
}
