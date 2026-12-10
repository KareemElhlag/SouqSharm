using SouqSharm.Reviews.Domain.Reviews;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Reviews.Application.Abstractions;

/// <summary>The Reviews module's unit of work (schema reviews).</summary>
public interface IReviewsUnitOfWork : IUnitOfWork;

public interface IReviewRepository : IRepository<Review, ReviewId>
{
    /// <summary>The customer's review of a target, removed or not (a removed one blocks a new one).</summary>
    Task<Review?> FindAsync(ReviewTarget target, Guid targetId, Guid customerId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Count and sum of ratings per target, changed with one atomic UPDATE (never read-modify-write), in the same
/// transaction as the review.
/// </summary>
public interface IRatingSummaries
{
    Task ApplyAsync(ReviewTarget target, Guid targetId, int countDelta, int sumDelta, CancellationToken cancellationToken = default);

    Task<RatingSummary> GetAsync(ReviewTarget target, Guid targetId, CancellationToken cancellationToken = default);
}

public sealed record RatingSummary(int Count, int Sum)
{
    public decimal Average => Count == 0 ? 0 : decimal.Round((decimal)Sum / Count, 1, MidpointRounding.AwayFromZero);
}

public interface IReviewQueries
{
    /// <summary>Public list for one target: not removed, newest first.</summary>
    Task<PagedList<ReviewItem>> ListForTargetAsync(ReviewTarget target, Guid targetId, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Every review about one store and its products (merchant read-only, team moderation), removed included.</summary>
    Task<PagedList<ReviewItem>> ListForStoreAsync(Guid storeId, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>
    /// The team's moderation list: every review, optionally one store (its own page and its listings), one target kind,
    /// removed or not, and a search in the comment; newest first with the id as tie-breaker.
    /// </summary>
    Task<PagedList<ReviewItem>> ListAllAsync(Guid? storeId, ReviewTarget? target, bool? removed, string? search, PageRequest page, CancellationToken cancellationToken = default);
}

public sealed record ReviewItem(
    Guid Id,
    string Target,
    Guid TargetId,
    Guid CustomerId,
    string CustomerName,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? EditedAtUtc,
    bool IsRemoved,
    string? RemovedReason,
    Guid StoreId = default);
