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
    [EndpointSummary("List activities, courses and services waiting for review.")]
    [EndpointDescription("Who: staff with catalog.manage. Optional kind filter (activities, courses, services); paged, with the version to send back when deciding.")]
    [HttpGet("pending")]
    [ProducesResponseType<PagedList<BookableListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Pending([FromQuery] string? kind, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListPendingBookablesQuery, PagedList<BookableListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListPendingBookablesQuery(kind, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("List every activity, course and service for the team.")]
    [EndpointDescription("Who: staff with catalog.manage. Every item in any state: kind=activities|courses|services (empty = all), state=Pending|Approved|Rejected|Archived (empty = all; an unknown value answers 400), storeId and text search (max 100 chars). Newest first with a stable order; paged (pageSize max 100). The review queue stays at /api/admin/bookables/pending.")]
    [HttpGet]
    [ProducesResponseType<PagedList<BookableListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> List(
        [FromQuery] string? kind,
        [FromQuery] string? state,
        [FromQuery] Guid? storeId,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListAllBookablesQuery, PagedList<BookableListItem>> handler,
        CancellationToken cancellationToken) =>
        Ask(handler, new ListAllBookablesQuery(kind, state, storeId, search, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Get one bookable for review.")]
    [EndpointDescription("Who: staff with catalog.manage. Full content, details, photos, approval state and version.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookableResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetBookableQuery, BookableResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetBookableQuery(id), cancellationToken);

    /// <summary>Texts in every offered language; details with their texts completed (only texts may change; omit to keep).</summary>
    [EndpointSummary("Approve a bookable with all translations.")]
    [EndpointDescription("Who: staff with catalog.manage. Body: the version the reviewer saw (409 if changed since), names, descriptions and highlights in every offered language and optional translated details. Visible once the store is Active with the matching capability.")]
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Approve(Guid id, ApproveBookableBody body, [FromServices] ICommandHandler<ApproveBookableCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ApproveBookableCommand(id, body.Version, body.Names, body.Descriptions, body.Highlights, body.Details?.GetRawText(), Me), cancellationToken);
    }

    [EndpointSummary("Reject a waiting bookable.")]
    [EndpointDescription("Who: staff with catalog.manage. Version guard (409) and a reason the merchant sees.")]
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("Get the category tree of one kind (team).")]
    [EndpointDescription("Who: staff with catalog.manage. Query kind is required (activities, courses or services); active and inactive categories.")]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BookableCategoryNode>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Tree([FromQuery] string kind, [FromServices] IQueryHandler<ListBookableCategoriesQuery, IReadOnlyList<BookableCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListBookableCategoriesQuery(kind, IncludeInactive: true), cancellationToken);

    [EndpointSummary("Create a bookable category.")]
    [EndpointDescription("Who: staff with catalog.manage. Kind, slug, names per language and an optional parent.")]
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateBookableCategoryCommand command, [FromServices] ICommandHandler<CreateBookableCategoryCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken).ConfigureAwait(false);
        return FromResult(result, id => Created($"/api/admin/bookable-categories/{id}", new CreatedId(id)));
    }

    [EndpointSummary("Rename or turn a bookable category on/off.")]
    [EndpointDescription("Who: staff with catalog.manage.")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("Search booking requests (team).")]
    [EndpointDescription("Who: staff with orders.manage. Filters: status, store, kind, number and dates; paged. status=OnHold lists the requests paused while an account is suspended.")]
    [HttpGet]
    [ProducesResponseType<PagedList<BookingListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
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

    [EndpointSummary("Get one booking request (team).")]
    [EndpointDescription("Who: staff with orders.manage. Full request with customer, date, people, options, estimate and status history.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetBookingQuery, BookingResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetBookingQuery(id), cancellationToken);

    [EndpointSummary("Move a booking request to its next status.")]
    [EndpointDescription("Who: staff with orders.manage. Forward only: Requested → Contacted → Confirmed → Completed; Cancelled while open, with a reason. Notifies the customer (BKB.Booking.StatusChanged). Body example: {\"status\":\"Confirmed\",\"note\":null}. A request On Hold cannot move until the account is restored (409), but it can be Cancelled; OnHold itself is not a status the team can set.")]
    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("Browse public activities, courses or services.")]
    [EndpointDescription("Who: anyone (anonymous). Path kind: activities, courses or services. Approved, not archived items of stores allowed to publish that kind; filters by category, store and text; paged.")]
    [HttpGet]
    [ProducesResponseType<PagedList<PublicBookableItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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

    [EndpointSummary("Get a public activity, course or service page.")]
    [EndpointDescription("Who: anyone (anonymous). Content, price and unit, duration, place, details (times, intakes, options) and photos. Hidden or unknown items answer 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PublicBookableResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(string kind, Guid id, [FromServices] IQueryHandler<GetPublicBookableQuery, PublicBookableResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetPublicBookableQuery(kind, id), cancellationToken);

    [EndpointSummary("List active categories of one kind.")]
    [EndpointDescription("Who: anyone (anonymous). Active categories as a tree.")]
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

    [EndpointSummary("Request a booking.")]
    [EndpointDescription("Who: individual customers with a verified account. Header Idempotency-Key is required; the same key returns the same request. Date is the day (activities, services) or a course start date; time \"HH:mm\" is one of the activity start times or inside the service opening hours; people 1–500 (or the activity capacity); options are service option codes or \"pickup\". Creates a request in Requested with a price estimate, notifies the store owner (BKB.Booking.Requested) and returns a WhatsApp link to the team. No payment. Requests left in Requested past the configured expiry (default 48 h) are cancelled by the system. Body example: {\"bookableId\":\"…\",\"date\":\"2027-01-10\",\"time\":\"09:00\",\"people\":2}.")]
    [HttpPost]
    [Authorize(Policy = AuthPolicies.Verified)]
    [ProducesResponseType<BookingPlaced>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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

    [EndpointSummary("List my booking requests.")]
    [EndpointDescription("Who: individual customers. Newest first; paged.")]
    [HttpGet]
    [ProducesResponseType<PagedList<BookingListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyBookingsQuery, PagedList<BookingListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyBookingsQuery(Me, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Get one of my booking requests.")]
    [EndpointDescription("Who: individual customers. Another customer's request answers 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetMyBookingQuery, BookingResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetMyBookingQuery(Me, id), cancellationToken);

    /// <summary>Only before the team confirmed; a reason is required.</summary>
    [EndpointSummary("Cancel my booking request.")]
    [EndpointDescription("Who: individual customers. Allowed while Requested or Contacted, with a reason; later states answer 409.")]
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
