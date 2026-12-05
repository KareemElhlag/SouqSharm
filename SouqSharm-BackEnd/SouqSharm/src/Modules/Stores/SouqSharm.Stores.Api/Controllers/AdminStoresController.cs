using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Application.Stores;

namespace SouqSharm.Stores.Api.Controllers;

/// <summary>Team dashboard: stores, their owner, status, settings and the review of profiles and photos.</summary>
[Route("api/admin/stores")]
[RequirePermission(StaffPermissions.StoresManage)]
public sealed class AdminStoresController : ApiControllerBase
{
    private Guid Actor => User.UserId();

    [HttpPost]
    [ProducesResponseType<CreateStoreResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateStoreBody body, [FromServices] ICommandHandler<CreateStoreCommand, CreateStoreResponse> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new CreateStoreCommand(body.CategoryId, body.Currency, body.SourceLanguage, body.Name, body.Description, Actor), cancellationToken);
        return FromResult(result, created => Created($"/api/admin/stores/{created.StoreId}", created));
    }

    [HttpGet]
    [ProducesResponseType<PagedList<StoreListItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListStoresQuery, PagedList<StoreListItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListStoresQuery(status, categoryId, search, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), list => Ok(list));
    }

    /// <summary>Waiting profile edits and photos, oldest first.</summary>
    [HttpGet("review-queue")]
    [ProducesResponseType<IReadOnlyList<StoreReviewItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewQueue([FromServices] IQueryHandler<StoreReviewQueueQuery, IReadOnlyList<StoreReviewItem>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new StoreReviewQueueQuery(), cancellationToken), items => Ok(items));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<StoreDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetStoreQuery, StoreDetailsResponse> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetStoreQuery(id), cancellationToken), store => Ok(store));
    }

    // ---- Owner --------------------------------------------------------------------------------------------------

    [HttpPost("{id:guid}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> LinkOwner(Guid id, OwnerBody body, [FromServices] ICommandHandler<LinkStoreOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new LinkStoreOwnerCommand(id, Required(body).UserId, Actor), cancellationToken);

    [HttpPut("{id:guid}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> TransferOwner(Guid id, OwnerBody body, [FromServices] ICommandHandler<TransferStoreOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new TransferStoreOwnerCommand(id, Required(body).UserId, Actor), cancellationToken);

    [HttpDelete("{id:guid}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> UnlinkOwner(Guid id, [FromServices] ICommandHandler<UnlinkStoreOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new UnlinkStoreOwnerCommand(id, Actor), cancellationToken);

    // ---- Status -------------------------------------------------------------------------------------------------

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Activate(Guid id, [FromServices] ICommandHandler<ActivateStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ActivateStoreCommand(id, Actor), cancellationToken);

    [HttpPost("{id:guid}/suspend")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Suspend(Guid id, ReasonBody body, [FromServices] ICommandHandler<SuspendStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SuspendStoreCommand(id, Required(body).Reason, Actor), cancellationToken);

    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Restore(Guid id, NoteBody? body, [FromServices] ICommandHandler<RestoreStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RestoreStoreCommand(id, body?.Note, Actor), cancellationToken);

    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Close(Guid id, ReasonBody body, [FromServices] ICommandHandler<CloseStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new CloseStoreCommand(id, Required(body).Reason, Actor), cancellationToken);

    /// <summary>Suspends the store and its owner's account together (both or neither).</summary>
    [HttpPost("{id:guid}/suspend-with-owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> SuspendWithOwner(Guid id, ReasonBody body, [FromServices] ICommandHandler<SuspendStoreAndOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SuspendStoreAndOwnerCommand(id, Required(body).Reason, Actor), cancellationToken);

    [HttpPost("{id:guid}/restore-with-owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RestoreWithOwner(Guid id, NoteBody? body, [FromServices] ICommandHandler<RestoreStoreAndOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RestoreStoreAndOwnerCommand(id, body?.Note, Actor), cancellationToken);

    // ---- Settings -----------------------------------------------------------------------------------------------

    [HttpPut("{id:guid}/capabilities")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Capabilities(Guid id, CapabilitiesBody body, [FromServices] ICommandHandler<ChangeStoreCapabilitiesCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeStoreCapabilitiesCommand(id, Required(body).Capabilities, Actor), cancellationToken);

    [HttpPut("{id:guid}/360-media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Panorama(Guid id, AllowedBody body, [FromServices] ICommandHandler<SetStore360MediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStore360MediaCommand(id, Required(body).Allowed), cancellationToken);

    [HttpPut("{id:guid}/category")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Category(Guid id, CategoryBody body, [FromServices] ICommandHandler<ChangeStoreCategoryCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeStoreCategoryCommand(id, Required(body).CategoryId, Actor), cancellationToken);

    /// <summary>Refused once the store has products (their prices are in the old currency).</summary>
    [HttpPut("{id:guid}/currency")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Currency(Guid id, CurrencyBody body, [FromServices] ICommandHandler<ChangeStoreCurrencyCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeStoreCurrencyCommand(id, Required(body).Currency, Actor), cancellationToken);

    [HttpPut("{id:guid}/direct-contact")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DirectContact(Guid id, ContactBody body, [FromServices] ICommandHandler<SetStoreDirectContactCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStoreDirectContactCommand(id, Required(body).Phone, body.Address, Actor), cancellationToken);

    [HttpPut("{id:guid}/location")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Location(Guid id, LocationBody body, [FromServices] ICommandHandler<SetStoreLocationCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStoreLocationCommand(id, Required(body).Latitude, body.Longitude, body.Address, Actor), cancellationToken);

    // ---- Review -------------------------------------------------------------------------------------------------

    /// <summary>Approves a profile edit with the texts in every offered language (iso code → text).</summary>
    [HttpPost("{id:guid}/profile-revisions/{revisionId:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> ApproveProfile(Guid id, Guid revisionId, TranslationsBody body, [FromServices] ICommandHandler<ApproveStoreProfileCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ApproveStoreProfileCommand(id, revisionId, Required(body).Names, body.Descriptions, Actor), cancellationToken);

    [HttpPost("{id:guid}/profile-revisions/{revisionId:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RejectProfile(Guid id, Guid revisionId, ReasonBody body, [FromServices] ICommandHandler<RejectStoreProfileCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RejectStoreProfileCommand(id, revisionId, Required(body).Reason, Actor), cancellationToken);

    [HttpPost("{id:guid}/media/{mediaId:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> ApproveMedia(Guid id, Guid mediaId, [FromServices] ICommandHandler<ApproveStoreMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ApproveStoreMediaCommand(id, mediaId, Actor), cancellationToken);

    [HttpPost("{id:guid}/media/{mediaId:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RejectMedia(Guid id, Guid mediaId, ReasonBody body, [FromServices] ICommandHandler<RejectStoreMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RejectStoreMediaCommand(id, mediaId, Required(body).Reason, Actor), cancellationToken);

    private async Task<IActionResult> Run<TCommand>(ICommandHandler<TCommand> handler, TCommand command, CancellationToken cancellationToken)
        where TCommand : ICommand
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(command, cancellationToken).ConfigureAwait(false));
    }

    private static T Required<T>(T? body)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(body);
        return body;
    }
}

public sealed record CreateStoreBody(Guid CategoryId, string Currency, string SourceLanguage, string Name, string? Description);

public sealed record OwnerBody(Guid UserId);

public sealed record ReasonBody(string Reason);

public sealed record NoteBody(string? Note);

public sealed record CapabilitiesBody(int Capabilities);

public sealed record AllowedBody(bool Allowed);

public sealed record CategoryBody(Guid CategoryId);

public sealed record CurrencyBody(string Currency);

public sealed record ContactBody(string? Phone, string? Address);

public sealed record TranslationsBody(IReadOnlyDictionary<string, string> Names, IReadOnlyDictionary<string, string>? Descriptions);
