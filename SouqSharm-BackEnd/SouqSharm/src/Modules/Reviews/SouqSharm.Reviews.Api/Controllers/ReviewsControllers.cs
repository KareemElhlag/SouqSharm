using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Reviews.Application.Abstractions;
using SouqSharm.Reviews.Application.Reviews;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Reviews.Api.Controllers;

/// <summary>
/// Reviews of a store or a product: everyone reads them; a customer writes, edits or withdraws their own (one each).
/// {target} is "stores", "products", "activities", "courses" or "services".
/// </summary>
[Route("api/{target:regex(^(stores|products|activities|courses|services)$)}/{targetId:guid}/reviews")]
public sealed class ReviewsController : ApiControllerBase
{
    [EndpointSummary("List reviews of a store, product, activity, course or service.")]
    [EndpointDescription("Who: anyone (anonymous). Path target: stores, products, activities, courses or services, then the target id. Returns the review count, the average rating and a page of reviews (removed reviews are not counted).")]
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<ReviewsPage>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List(string target, Guid targetId, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListReviewsQuery, ReviewsPage> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListReviewsQuery(target, targetId, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), reviews => Ok(reviews));
    }

    /// <summary>Writes or replaces my review (rating 1–5, optional comment).</summary>
    [EndpointSummary("Write or edit my review.")]
    [EndpointDescription("Who: active individual customers. One review per customer per target: the first call writes it, the next calls edit it. Rating 1–5, optional comment up to 2000 characters. Updates the target's rating summary. A review removed by the team cannot be edited (409). Body example: {\"rating\":5,\"comment\":\"Great trip\"}.")]
    [HttpPut("mine")]
    [Authorize(Policy = AuthPolicies.Individual)]
    [ProducesResponseType<CreatedReview>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Write(string target, Guid targetId, ReviewBody body, [FromServices] ICommandHandler<WriteMyReviewCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new WriteMyReviewCommand(User.UserId(), target, targetId, body.Rating, body.Comment), cancellationToken);
        return FromResult(result, id => Ok(new CreatedReview(id)));
    }

    [EndpointSummary("Withdraw my review.")]
    [EndpointDescription("Who: individual customers. Deletes the customer's own review and takes it out of the rating summary. A review removed by the team stays (409).")]
    [HttpDelete("mine")]
    [Authorize(Policy = AuthPolicies.Individual)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Withdraw(string target, Guid targetId, [FromServices] ICommandHandler<WithdrawMyReviewCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new WithdrawMyReviewCommand(User.UserId(), target, targetId), cancellationToken));
    }
}

/// <summary>The reviews of the merchant's own store.</summary>
[Route("api/merchant/store/reviews")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantReviewsController : ApiControllerBase
{
    [EndpointSummary("List reviews on my store and its listings.")]
    [EndpointDescription("Who: merchants. Reviews written on the merchant's store and on its products and bookables, newest first.")]
    [HttpGet]
    [ProducesResponseType<PagedList<ReviewItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyStoreReviewsQuery, PagedList<ReviewItem>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListMyStoreReviewsQuery(User.UserId(), Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), reviews => Ok(reviews));
    }
}

/// <summary>Team: removes a review with a reason (the customer cannot post a new one for the same target).</summary>
[Route("api/admin/reviews")]
[RequirePermission(StaffPermissions.Moderation)]
public sealed class AdminReviewsController : ApiControllerBase
{
    [EndpointSummary("List reviews for moderation.")]
    [EndpointDescription("Who: staff with moderation. Every review, removed included: storeId (the store page and its products and bookables), target=stores|products|activities|courses|services (an unknown value answers 400), removed=true|false and a search in the comment (max 100 chars). Newest first with a stable order; paged (pageSize max 100).")]
    [HttpGet]
    [ProducesResponseType<PagedList<ReviewItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? storeId,
        [FromQuery] string? target,
        [FromQuery] bool? removed,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListAllReviewsQuery, PagedList<ReviewItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListAllReviewsQuery(storeId, target, removed, search, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), reviews => Ok(reviews));
    }

    [EndpointSummary("Remove a review (moderation).")]
    [EndpointDescription("Who: staff with moderation. A reason is required; the review is hidden, taken out of the rating summary, and blocks the author from writing a new one on the same target.")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remove(Guid id, RemoveReviewBody body, [FromServices] ICommandHandler<RemoveReviewCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new RemoveReviewCommand(id, body.Reason, User.UserId()), cancellationToken));
    }
}

public sealed record ReviewBody(int Rating, string? Comment);

public sealed record CreatedReview(Guid Id);

public sealed record RemoveReviewBody(string Reason);
