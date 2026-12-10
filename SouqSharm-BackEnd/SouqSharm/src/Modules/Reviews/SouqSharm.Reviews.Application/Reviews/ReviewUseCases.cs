using SouqSharm.Bookables.Contracts;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.Reviews.Application.Abstractions;
using SouqSharm.Reviews.Domain.Errors;
using SouqSharm.Reviews.Domain.Reviews;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Reviews.Application.Reviews;

/// <summary>PUT /api/{stores|products|activities|courses|services}/{id}/reviews/mine: writes the customer's review or edits it.</summary>
public sealed record WriteMyReviewCommand(Guid CustomerId, string Target, Guid TargetId, int Rating, string? Comment) : ICommand<Guid>;

/// <summary>DELETE …/reviews/mine: the author withdraws the review (a new one may be written later).</summary>
public sealed record WithdrawMyReviewCommand(Guid CustomerId, string Target, Guid TargetId) : ICommand;

/// <summary>POST /api/admin/reviews/{id}/remove (permission moderation).</summary>
public sealed record RemoveReviewCommand(Guid ReviewId, string Reason, Guid ActorId) : ICommand;

/// <summary>GET /api/{stores|products}/{id}/reviews: the summary and one page of reviews.</summary>
public sealed record ListReviewsQuery(string Target, Guid TargetId, int Page = 1, int PageSize = 20) : IQuery<ReviewsPage>;

/// <summary>GET /api/merchant/reviews: everything about the merchant's store and products (read only).</summary>
public sealed record ListMyStoreReviewsQuery(Guid MerchantId, int Page = 1, int PageSize = 20) : IQuery<PagedList<ReviewItem>>;

/// <summary>GET /api/admin/reviews (permission moderation): every review, filtered by store, target kind, removed and comment text.</summary>
public sealed record ListAllReviewsQuery(Guid? StoreId, string? Target, bool? Removed, string? Search, int Page = 1, int PageSize = 20) : IQuery<PagedList<ReviewItem>>;

public sealed record ReviewsPage(int Count, decimal Average, PagedList<ReviewItem> Reviews);

internal static class ReviewInput
{
    public static Result<ReviewTarget> Target(string? target) => target?.Trim().ToUpperInvariant() switch
    {
        "STORE" or "STORES" => ReviewTarget.Store,
        "PRODUCT" or "PRODUCTS" => ReviewTarget.Product,
        "ACTIVITY" or "ACTIVITIES" or "COURSE" or "COURSES" or "SERVICE" or "SERVICES" => ReviewTarget.Bookable,
        _ => ReviewErrors.TargetInvalid,
    };

    /// <summary>For a bookable target: the kind the route names ("activity", "course", "service"), else null.</summary>
    public static string? BookableKind(string? target) => target?.Trim().ToUpperInvariant() switch
    {
        "ACTIVITY" or "ACTIVITIES" => "activity",
        "COURSE" or "COURSES" => "course",
        "SERVICE" or "SERVICES" => "service",
        _ => null,
    };
}

internal sealed class WriteMyReviewHandler(
    IAccountDirectory accounts,
    IStoreDirectory stores,
    IProductDirectory products,
    IBookableDirectory bookables,
    IReviewRepository reviews,
    IRatingSummaries summaries,
    IReviewsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<WriteMyReviewCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(WriteMyReviewCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var target = ReviewInput.Target(command.Target);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var author = await accounts.FindAsync(command.CustomerId, cancellationToken).ConfigureAwait(false);
        if (author is null || author.Kind != AccountKind.Individual)
        {
            return ReviewErrors.NotCustomer;
        }

        if (!author.IsActive)
        {
            return ReviewErrors.AuthorInactive;
        }

        var storeId = await StoreOfAsync(target.Value, ReviewInput.BookableKind(command.Target), command.TargetId, cancellationToken).ConfigureAwait(false);
        if (storeId.IsFailure)
        {
            return storeId.Error;
        }

        var now = clock.UtcNow;
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var existing = await reviews.FindAsync(target.Value, command.TargetId, command.CustomerId, ct).ConfigureAwait(false);
                if (existing is null)
                {
                    var written = Review.Write(target.Value, command.TargetId, storeId.Value, command.CustomerId, command.Rating, command.Comment, now);
                    if (written.IsFailure)
                    {
                        return Result.Failure<Guid>(written.Error);
                    }

                    // Two first reviews at once: the unique (target, customer) index answers 409.
                    reviews.Add(written.Value);
                    await summaries.ApplyAsync(target.Value, command.TargetId, 1, command.Rating, ct).ConfigureAwait(false);
                    await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                    return Result.Success(written.Value.Id.Value);
                }

                var oldRating = existing.Rating;
                var edited = existing.Edit(command.Rating, command.Comment, now);
                if (edited.IsFailure)
                {
                    return Result.Failure<Guid>(edited.Error);
                }

                await summaries.ApplyAsync(target.Value, command.TargetId, 0, command.Rating - oldRating, ct).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success(existing.Id.Value);
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The store behind the target. It must be live (and a product visible); nobody reviews their own store.</summary>
    private async Task<Result<Guid>> StoreOfAsync(ReviewTarget target, string? bookableKind, Guid targetId, CancellationToken cancellationToken)
    {
        var storeId = targetId;
        if (target == ReviewTarget.Bookable)
        {
            var bookable = await bookables.GetAsync(targetId, cancellationToken).ConfigureAwait(false);
            if (bookable is null || !bookable.IsVisible || bookable.Kind != bookableKind)
            {
                return ReviewErrors.TargetNotFound;
            }

            storeId = bookable.StoreId;
        }

        if (target == ReviewTarget.Product)
        {
            var product = await products.GetAsync(targetId, cancellationToken).ConfigureAwait(false);
            if (product is null || !product.IsVisible)
            {
                return ReviewErrors.TargetNotFound;
            }

            storeId = product.StoreId;
        }

        var store = await stores.GetAsync(storeId, cancellationToken).ConfigureAwait(false);
        return store is { IsActive: true } ? storeId : ReviewErrors.TargetNotFound;
    }
}

internal sealed class WithdrawMyReviewHandler(
    IReviewRepository reviews,
    IRatingSummaries summaries,
    IReviewsUnitOfWork unitOfWork) : ICommandHandler<WithdrawMyReviewCommand>
{
    public async Task<Result> HandleAsync(WithdrawMyReviewCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var target = ReviewInput.Target(command.Target);
        if (target.IsFailure)
        {
            return target.Error;
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var review = await reviews.FindAsync(target.Value, command.TargetId, command.CustomerId, ct).ConfigureAwait(false);
                if (review is null)
                {
                    return Result.Failure(ReviewErrors.NotFound);
                }

                if (review.IsRemoved)
                {
                    // Removed by the team: stays as the block on a new review.
                    return Result.Failure(ReviewErrors.Removed);
                }

                reviews.Remove(review);
                await summaries.ApplyAsync(review.Target, review.TargetId, -1, -review.Rating, ct).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class RemoveReviewHandler(
    IReviewRepository reviews,
    IRatingSummaries summaries,
    IReviewsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<RemoveReviewCommand>
{
    public async Task<Result> HandleAsync(RemoveReviewCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var review = await reviews.GetByIdAsync(new ReviewId(command.ReviewId), ct).ConfigureAwait(false);
                if (review is null)
                {
                    return Result.Failure(ReviewErrors.NotFound);
                }

                var removed = review.Remove(command.Reason, command.ActorId, clock.UtcNow);
                if (removed.IsFailure)
                {
                    return removed;
                }

                await summaries.ApplyAsync(review.Target, review.TargetId, -1, -review.Rating, ct).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListReviewsHandler(IReviewQueries queries, IRatingSummaries summaries, IAccountDirectory accounts) : IQueryHandler<ListReviewsQuery, ReviewsPage>
{
    public async Task<Result<ReviewsPage>> HandleAsync(ListReviewsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var target = ReviewInput.Target(query.Target);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var summary = await summaries.GetAsync(target.Value, query.TargetId, cancellationToken).ConfigureAwait(false);
        var page = await queries.ListForTargetAsync(target.Value, query.TargetId, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
        return new ReviewsPage(summary.Count, summary.Average, await ReviewNames.FillAsync(page, accounts, cancellationToken).ConfigureAwait(false));
    }
}

internal sealed class ListMyStoreReviewsHandler(IStoreDirectory stores, IReviewQueries queries, IAccountDirectory accounts) : IQueryHandler<ListMyStoreReviewsQuery, PagedList<ReviewItem>>
{
    public async Task<Result<PagedList<ReviewItem>>> HandleAsync(ListMyStoreReviewsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var store = await stores.GetByOwnerAsync(query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return ReviewErrors.TargetNotFound;
        }

        var page = await queries.ListForStoreAsync(store.StoreId, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
        return await ReviewNames.FillAsync(page, accounts, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListAllReviewsHandler(IReviewQueries queries, IAccountDirectory accounts) : IQueryHandler<ListAllReviewsQuery, PagedList<ReviewItem>>
{
    public async Task<Result<PagedList<ReviewItem>>> HandleAsync(ListAllReviewsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        ReviewTarget? target = null;
        if (!string.IsNullOrWhiteSpace(query.Target))
        {
            var parsed = ReviewInput.Target(query.Target);
            if (parsed.IsFailure)
            {
                return ListFilters.Invalid("target");
            }

            target = parsed.Value;
        }

        var page = await queries.ListAllAsync(
            query.StoreId, target, query.Removed, SearchText.Normalize(query.Search), new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
        return await ReviewNames.FillAsync(page, accounts, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Author names come from Identity (Reviews keeps only the id); one lookup per distinct author on the page.</summary>
internal static class ReviewNames
{
    public static async Task<PagedList<ReviewItem>> FillAsync(PagedList<ReviewItem> page, IAccountDirectory accounts, CancellationToken cancellationToken)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var customerId in page.Items.Select(i => i.CustomerId).Distinct())
        {
            var account = await accounts.FindAsync(customerId, cancellationToken).ConfigureAwait(false);
            names[customerId] = account?.DisplayName ?? string.Empty;
        }

        return page.Map(item => item with { CustomerName = names.GetValueOrDefault(item.CustomerId, string.Empty) });
    }
}
