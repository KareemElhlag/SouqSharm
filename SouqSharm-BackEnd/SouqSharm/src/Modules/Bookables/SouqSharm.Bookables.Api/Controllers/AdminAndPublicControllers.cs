using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Application.Categories;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Api.Controllers;

/// <summary>Team: the review queue of activities, courses and services. Approval takes the version the reviewer saw (409 if it changed).</summary>
[Route("api/admin/bookables")]
[RequirePermission(StaffPermissions.CatalogManage)]
public sealed class AdminBookablesController : BookablesControllerBase
{
    /// <summary>Kind: activities, courses or services (empty = all).</summary>
    [HttpGet("pending")]
    [ProducesResponseType<PagedList<BookableListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Pending([FromQuery] string? kind, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListPendingBookablesQuery, PagedList<BookableListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListPendingBookablesQuery(kind, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookableResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetBookableQuery, BookableResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetBookableQuery(id), cancellationToken);

    /// <summary>Texts in every offered language; details with their texts completed (only texts may change; omit to keep).</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Approve(Guid id, ApproveBookableBody body, [FromServices] ICommandHandler<ApproveBookableCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ApproveBookableCommand(id, body.Version, body.Names, body.Descriptions, body.Highlights, body.Details?.GetRawText(), Me), cancellationToken);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Reject(Guid id, VersionedReasonBody body, [FromServices] ICommandHandler<RejectBookableCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new RejectBookableCommand(id, body.Version, body.Reason, Me), cancellationToken);
    }
}

/// <summary>Team: categories of activities, courses and services (one tree per kind; a category can be turned off).</summary>
[Route("api/admin/bookable-categories")]
[RequirePermission(StaffPermissions.CatalogManage)]
public sealed class AdminBookableCategoriesController : BookablesControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BookableCategoryNode>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Tree([FromQuery] string kind, [FromServices] IQueryHandler<ListBookableCategoriesQuery, IReadOnlyList<BookableCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListBookableCategoriesQuery(kind, IncludeInactive: true), cancellationToken);

    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateBookableCategoryCommand command, [FromServices] ICommandHandler<CreateBookableCategoryCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken).ConfigureAwait(false);
        return FromResult(result, id => Created($"/api/admin/bookable-categories/{id}", new CreatedId(id)));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Update(Guid id, BookableCategoryBody body, [FromServices] ICommandHandler<UpdateBookableCategoryCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateBookableCategoryCommand(id, body.Names, body.IsActive), cancellationToken);
    }
}

/// <summary>Team: every booking request and its status (Contacted, Confirmed, Completed, Cancelled with a reason).</summary>
[Route("api/admin/bookings")]
[RequirePermission(StaffPermissions.OrdersManage)]
public sealed class AdminBookingsController : BookablesControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedList<BookingListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] Guid? storeId,
        [FromQuery] string? kind,
        [FromQuery] string? number,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListBookingsQuery, PagedList<BookingListItem>> handler,
        CancellationToken cancellationToken) =>
        Ask(handler, new ListBookingsQuery(status, storeId, kind, number, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetBookingQuery, BookingResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetBookingQuery(id), cancellationToken);

    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Status(Guid id, BookingStatusBody body, [FromServices] ICommandHandler<ChangeBookingStatusCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ChangeBookingStatusCommand(id, body.Status, body.Note, Me), cancellationToken);
    }
}

/// <summary>Public catalog of one kind (no sign-in): items, one item and the category tree.</summary>
[Route("api/" + KindRoute)]
[AllowAnonymous]
public sealed class PublicBookablesController : BookablesControllerBase
{
    /// <summary>
    /// Sort: "newest" (default), "price" or "-price". A category includes its sub-categories. deliveryMode: OnSite,
    /// Online or AtCustomer. startsFrom (courses): at least one start date on or after this day (yyyy-MM-dd).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<PagedList<PublicBookableItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Browse(
        string kind,
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? storeId,
        [FromQuery] string? search,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] int? maxDurationMinutes,
        [FromQuery] string? deliveryMode,
        [FromQuery] string? area,
        [FromQuery] DateOnly? startsFrom,
        [FromQuery] string? sort,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<BrowseBookablesQuery, PagedList<PublicBookableItem>> handler,
        CancellationToken cancellationToken) =>
        Ask(handler, new BrowseBookablesQuery(kind, categoryId, storeId, search, minPrice, maxPrice, maxDurationMinutes, deliveryMode, area, startsFrom, sort, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PublicBookableResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(string kind, Guid id, [FromServices] IQueryHandler<GetPublicBookableQuery, PublicBookableResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetPublicBookableQuery(kind, id), cancellationToken);

    [HttpGet("categories")]
    [ProducesResponseType<IReadOnlyList<BookableCategoryNode>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Categories(string kind, [FromServices] IQueryHandler<ListBookableCategoriesQuery, IReadOnlyList<BookableCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListBookableCategoriesQuery(kind, IncludeInactive: false), cancellationToken);
}

/// <summary>
/// The customer's booking requests. Booking needs a verified account and an Idempotency-Key header (the same key again
/// returns the same request); the answer carries the WhatsApp link to the team.
/// </summary>
[Route("api/bookings")]
[Authorize(Policy = AuthPolicies.Individual)]
public sealed class BookingsController : BookablesControllerBase
{
    public const string IdempotencyHeader = "Idempotency-Key";

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Verified)]
    [ProducesResponseType<BookingPlaced>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Book(
        [FromHeader(Name = IdempotencyHeader)] string? idempotencyKey,
        BookingBody body,
        [FromServices] ICommandHandler<RequestBookingCommand, BookingPlaced> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var command = new RequestBookingCommand(Me, idempotencyKey, body.BookableId, body.Date, body.Time, body.People, body.Options, body.Notes);
        return FromResult(await handler.HandleAsync(command, cancellationToken), placed => Ok(placed));
    }

    [HttpGet]
    [ProducesResponseType<PagedList<BookingListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyBookingsQuery, PagedList<BookingListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyBookingsQuery(Me, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetMyBookingQuery, BookingResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetMyBookingQuery(Me, id), cancellationToken);

    /// <summary>Only before the team confirmed; a reason is required.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Cancel(Guid id, ReasonBody body, [FromServices] ICommandHandler<CancelMyBookingCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new CancelMyBookingCommand(Me, id, body.Reason), cancellationToken);
    }
}

public sealed record ApproveBookableBody(
    uint Version,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string>? Descriptions,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? Highlights,
    System.Text.Json.JsonElement? Details);

public sealed record VersionedReasonBody(uint Version, string Reason);

public sealed record BookableCategoryBody(IReadOnlyDictionary<string, string> Names, bool IsActive);

public sealed record BookingStatusBody(string Status, string? Note);

public sealed record ReasonBody(string Reason);

/// <param name="Date">yyyy-MM-dd: the day, or one of the course start dates.</param>
/// <param name="Time">HH:mm (activities: a start time; services: inside the opening hours).</param>
/// <param name="Options">Service option codes, or "pickup" for an activity with pickup.</param>
public sealed record BookingBody(Guid BookableId, DateOnly? Date, string? Time, int People, IReadOnlyList<string>? Options, string? Notes);
