using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Api.Controllers;

/// <summary>
/// The merchant's activities, courses or services ({kind}). The store comes from the account link and must hold the
/// capability of the kind; another store's item answers 404. Any change customers see goes back to Pending.
/// </summary>
[Route("api/merchant/" + KindRoute)]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantBookablesController : BookablesControllerBase
{
    [EndpointSummary("Create an activity, course or service (Pending).")]
    [EndpointDescription("Who: merchants whose store holds the matching capability (403 otherwise). Path kind: activities, courses or services. Texts in one source language, price and price unit, duration, delivery mode, place and kind-specific details (JSON). Waits for the team before it shows.")]
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(string kind, CreateBookableBody body, [FromServices] ICommandHandler<CreateBookableCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var command = new CreateBookableCommand(Me, kind, body.CategoryId, body.SourceLanguage, body.Name, body.Description, body.Highlights, body.Price,
            body.PriceUnit, body.DurationMinutes, body.DeliveryMode, body.Latitude, body.Longitude, body.AreaCode, body.Details?.GetRawText());
        return FromResult(await handler.HandleAsync(command, cancellationToken), id => Created($"/api/merchant/{kind}/{id}", new CreatedId(id)));
    }

    /// <summary>State: Pending, Approved, Rejected or Archived (empty = all).</summary>
    [EndpointSummary("List my activities, courses or services.")]
    [EndpointDescription("Who: merchants. Optional state filter; paged.")]
    [HttpGet]
    [ProducesResponseType<PagedList<BookableListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> List(string kind, [FromQuery] string? state, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyBookablesQuery, PagedList<BookableListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyBookablesQuery(Me, kind, state, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Get one of my bookables.")]
    [EndpointDescription("Who: merchants. Another store's item answers 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookableResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(string kind, Guid id, [FromServices] IQueryHandler<GetMyBookableQuery, BookableResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetMyBookableQuery(Me, kind, id), cancellationToken);

    [EndpointSummary("Update my bookable's content, price and place.")]
    [EndpointDescription("Who: merchants. Any change the customer sees sends the item back to Pending.")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Update(string kind, Guid id, UpdateBookableBody body, [FromServices] ICommandHandler<UpdateBookableCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateBookableCommand(Me, kind, id, body.CategoryId, body.Name, body.Description, body.Highlights, body.Price, body.PriceUnit,
            body.DurationMinutes, body.DeliveryMode, body.Latitude, body.Longitude, body.AreaCode), cancellationToken);
    }

    /// <summary>The kind's details (JSON with "v"; see docs/build/20-bookables.md).</summary>
    [EndpointSummary("Replace my bookable's kind-specific details.")]
    [EndpointDescription("Who: merchants. Body is the details JSON for the kind (activity times and capacity, course intakes, service hours and options). Sends the item back to Pending.")]
    [HttpPut("{id:guid}/details")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Details(string kind, Guid id, [FromBody] JsonElement details, [FromServices] ICommandHandler<ChangeBookableDetailsCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeBookableDetailsCommand(Me, kind, id, details.GetRawText()), cancellationToken);

    /// <summary>Adds a photo from an upload (POST api/files, purpose "bookable-media").</summary>
    [EndpointSummary("Add a photo to my bookable.")]
    [EndpointDescription("Who: merchants. Upload key from POST /api/files; at most 20 photos; 360° needs the store flag. Sends the item back to Pending.")]
    [HttpPost("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> AddMedia(string kind, Guid id, BookableMediaBody body, [FromServices] ICommandHandler<AddBookableMediaCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new AddBookableMediaCommand(Me, kind, id, body.FileKey, body.Kind, body.SortOrder), cancellationToken);
    }

    [EndpointSummary("Remove a photo from my bookable.")]
    [EndpointDescription("Who: merchants. Query: fileKey. Sends the item back to Pending.")]
    [HttpDelete("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> RemoveMedia(string kind, Guid id, [FromQuery] string fileKey, [FromServices] ICommandHandler<RemoveBookableMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveBookableMediaCommand(Me, kind, id, fileKey), cancellationToken);

    [EndpointSummary("Archive my bookable.")]
    [EndpointDescription("Who: merchants. Hidden from the public; past bookings keep their copy.")]
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Archive(string kind, Guid id, [FromServices] ICommandHandler<ArchiveBookableCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ArchiveBookableCommand(Me, kind, id), cancellationToken);

    /// <summary>Back from the archive: waits for the team again.</summary>
    [EndpointSummary("Bring my bookable back from the archive.")]
    [EndpointDescription("Who: merchants. It waits for the team again before it shows.")]
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Unarchive(string kind, Guid id, [FromServices] ICommandHandler<UnarchiveBookableCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new UnarchiveBookableCommand(Me, kind, id), cancellationToken);
}

/// <summary>Booking requests for the merchant's store: read only (the team follows them on WhatsApp).</summary>
[Route("api/merchant/bookings")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantBookingsController : BookablesControllerBase
{
    [EndpointSummary("List booking requests for my store.")]
    [EndpointDescription("Who: merchants. Read-only; optional status filter; paged. OnHold marks requests paused while an account is suspended.")]
    [HttpGet]
    [ProducesResponseType<PagedList<BookingListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListStoreBookingsQuery, PagedList<BookingListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListStoreBookingsQuery(Me, status, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Get one booking request for my store.")]
    [EndpointDescription("Who: merchants. Read-only. Another store's request answers 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetStoreBookingQuery, BookingResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetStoreBookingQuery(Me, id), cancellationToken);
}

/// <param name="PriceUnit">Activities: PerPerson or PerGroup; courses: PerCourse or PerPerson; services: PerHour or Fixed.</param>
/// <param name="DeliveryMode">Activities: OnSite; courses: OnSite or Online; services: OnSite or AtCustomer.</param>
/// <param name="Details">The kind's details JSON.</param>
public sealed record CreateBookableBody(
    Guid CategoryId,
    string SourceLanguage,
    string Name,
    string? Description,
    IReadOnlyList<string>? Highlights,
    decimal Price,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    decimal? Latitude,
    decimal? Longitude,
    string? AreaCode,
    JsonElement? Details);

public sealed record UpdateBookableBody(
    Guid CategoryId,
    string Name,
    string? Description,
    IReadOnlyList<string>? Highlights,
    decimal Price,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    decimal? Latitude,
    decimal? Longitude,
    string? AreaCode);

public sealed record BookableMediaBody(string FileKey, string? Kind, int SortOrder);
