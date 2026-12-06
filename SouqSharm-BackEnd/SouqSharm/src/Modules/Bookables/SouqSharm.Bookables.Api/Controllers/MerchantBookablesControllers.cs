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
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(string kind, CreateBookableBody body, [FromServices] ICommandHandler<CreateBookableCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var command = new CreateBookableCommand(Me, kind, body.CategoryId, body.SourceLanguage, body.Name, body.Description, body.Highlights, body.Price,
            body.PriceUnit, body.DurationMinutes, body.DeliveryMode, body.Latitude, body.Longitude, body.AreaCode, body.Details?.GetRawText());
        return FromResult(await handler.HandleAsync(command, cancellationToken), id => Created($"/api/merchant/{kind}/{id}", new CreatedId(id)));
    }

    /// <summary>State: Pending, Approved, Rejected or Archived (empty = all).</summary>
    [HttpGet]
    [ProducesResponseType<PagedList<BookableListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List(string kind, [FromQuery] string? state, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyBookablesQuery, PagedList<BookableListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyBookablesQuery(Me, kind, state, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookableResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(string kind, Guid id, [FromServices] IQueryHandler<GetMyBookableQuery, BookableResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetMyBookableQuery(Me, kind, id), cancellationToken);

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Update(string kind, Guid id, UpdateBookableBody body, [FromServices] ICommandHandler<UpdateBookableCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateBookableCommand(Me, kind, id, body.CategoryId, body.Name, body.Description, body.Highlights, body.Price, body.PriceUnit,
            body.DurationMinutes, body.DeliveryMode, body.Latitude, body.Longitude, body.AreaCode), cancellationToken);
    }

    /// <summary>The kind's details (JSON with "v"; see docs/build/20-bookables.md).</summary>
    [HttpPut("{id:guid}/details")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Details(string kind, Guid id, [FromBody] JsonElement details, [FromServices] ICommandHandler<ChangeBookableDetailsCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeBookableDetailsCommand(Me, kind, id, details.GetRawText()), cancellationToken);

    /// <summary>Adds a photo from an upload (POST api/files, purpose "bookable-media").</summary>
    [HttpPost("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> AddMedia(string kind, Guid id, BookableMediaBody body, [FromServices] ICommandHandler<AddBookableMediaCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new AddBookableMediaCommand(Me, kind, id, body.FileKey, body.Kind, body.SortOrder), cancellationToken);
    }

    [HttpDelete("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RemoveMedia(string kind, Guid id, [FromQuery] string fileKey, [FromServices] ICommandHandler<RemoveBookableMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveBookableMediaCommand(Me, kind, id, fileKey), cancellationToken);

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Archive(string kind, Guid id, [FromServices] ICommandHandler<ArchiveBookableCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ArchiveBookableCommand(Me, kind, id), cancellationToken);

    /// <summary>Back from the archive: waits for the team again.</summary>
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Unarchive(string kind, Guid id, [FromServices] ICommandHandler<UnarchiveBookableCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new UnarchiveBookableCommand(Me, kind, id), cancellationToken);
}

/// <summary>Booking requests for the merchant's store: read only (the team follows them on WhatsApp).</summary>
[Route("api/merchant/bookings")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantBookingsController : BookablesControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedList<BookingListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListStoreBookingsQuery, PagedList<BookingListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListStoreBookingsQuery(Me, status, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
