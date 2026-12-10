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

    [EndpointSummary("Create a store (Draft).")]
    [EndpointDescription("Who: staff with stores.manage. Creates a Draft store with a store number (SS-…), a category, a currency and a first profile (name/description in one language) that waits for approval. Capabilities start from the category defaults. The store does nothing publicly until it has an owner, an approved profile and is activated.")]
    [HttpPost]
    [ProducesResponseType<CreateStoreResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(CreateStoreBody body, [FromServices] ICommandHandler<CreateStoreCommand, CreateStoreResponse> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new CreateStoreCommand(body.CategoryId, body.Currency, body.SourceLanguage, body.Name, body.Description, Actor), cancellationToken);
        return FromResult(result, created => Created($"/api/admin/stores/{created.StoreId}", created));
    }

    [EndpointSummary("List stores for the team.")]
    [EndpointDescription("Who: staff with stores.manage. Every store, filtered by status (Draft, Active, Suspended, Closed), category, exact store number (number=SS-100001, the lookup before linking a merchant) and text search (max 100 chars), newest first with a stable order, paged (pageSize max 100). Example: GET /api/admin/stores?number=SS-100001.")]
    [HttpGet]
    [ProducesResponseType<PagedList<StoreListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromQuery] string? number,
        [FromServices] IQueryHandler<ListStoresQuery, PagedList<StoreListItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListStoresQuery(status, categoryId, search, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize, number);
        return FromResult(await handler.HandleAsync(query, cancellationToken), list => Ok(list));
    }

    /// <summary>Waiting profile edits and photos, oldest first.</summary>
    [EndpointSummary("List store items waiting for review.")]
    [EndpointDescription("Who: staff with stores.manage. Profile edits and photos waiting for approval, oldest first.")]
    [HttpGet("review-queue")]
    [ProducesResponseType<IReadOnlyList<StoreReviewItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ReviewQueue([FromServices] IQueryHandler<StoreReviewQueueQuery, IReadOnlyList<StoreReviewItem>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new StoreReviewQueueQuery(), cancellationToken), items => Ok(items));
    }

    [EndpointSummary("Get one store with everything the team sees.")]
    [EndpointDescription("Who: staff with stores.manage. Status, owner, profile and pending revision, photos with their review state, settings and capabilities.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<StoreDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetStoreQuery, StoreDetailsResponse> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetStoreQuery(id), cancellationToken), store => Ok(store));
    }

    // ---- Owner --------------------------------------------------------------------------------------------------

    [EndpointSummary("Link a merchant account to the store as its owner.")]
    [EndpointDescription("Who: staff with stores.manage. The account must exist, be a merchant, be active, have its email confirmed (when it has one) and own no other store (one merchant, one store). Refused when the store is Closed or already has an owner (409). Body example: {\"userId\":\"…\"}. Notifies the merchant in the app (STR.Store.OwnerLinked). Find the store by number with GET /api/admin/stores?number=SS-… and eligible merchants with GET /api/admin/merchants?unlinked=true.")]
    [HttpPost("{id:guid}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> LinkOwner(Guid id, OwnerBody body, [FromServices] ICommandHandler<LinkStoreOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new LinkStoreOwnerCommand(id, Required(body).UserId, Actor), cancellationToken);

    [EndpointSummary("Hand the store to another merchant account.")]
    [EndpointDescription("Who: staff with stores.manage. Replaces the owner in one step (works while Active); the new account must pass the same checks as linking. Notifies the new owner in the app (STR.Store.OwnerLinked) and, once the transfer has committed, the previous owner (STR.Store.OwnerRemoved). A conflict (the new merchant already owns a store, the store is Closed) answers 409 and changes nothing; the store id and its history stay.")]
    [HttpPut("{id:guid}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> TransferOwner(Guid id, OwnerBody body, [FromServices] ICommandHandler<TransferStoreOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new TransferStoreOwnerCommand(id, Required(body).UserId, Actor), cancellationToken);

    [EndpointSummary("Remove the store's owner.")]
    [EndpointDescription("Who: staff with stores.manage. Refused while the store is Active (a live store always has someone responsible).")]
    [HttpDelete("{id:guid}/owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UnlinkOwner(Guid id, [FromServices] ICommandHandler<UnlinkStoreOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new UnlinkStoreOwnerCommand(id, Actor), cancellationToken);

    // ---- Status -------------------------------------------------------------------------------------------------

    [EndpointSummary("Activate a Draft store (go live).")]
    [EndpointDescription("Who: staff with stores.manage. Draft to Active. Needs an approved profile and a linked owner (409 otherwise). Once Active, the store shows publicly and can publish what its capabilities allow.")]
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Activate(Guid id, [FromServices] ICommandHandler<ActivateStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ActivateStoreCommand(id, Actor), cancellationToken);

    [EndpointSummary("Suspend an Active store.")]
    [EndpointDescription("Who: staff with stores.manage. Active to Suspended with a reason (logged in the status history). The store and its products/bookables stop showing publicly. Notifies the owner in the app with the reason (STR.Store.Suspended).")]
    [HttpPost("{id:guid}/suspend")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Suspend(Guid id, ReasonBody body, [FromServices] ICommandHandler<SuspendStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SuspendStoreCommand(id, Required(body).Reason, Actor), cancellationToken);

    [EndpointSummary("Restore a Suspended store.")]
    [EndpointDescription("Who: staff with stores.manage. Suspended to Active with an optional note; the same go-live rules as activation apply. Notifies the owner in the app (STR.Store.Restored). In the store transaction the store's purchase and booking requests On Hold go back to the status they had (a request back in Requested gets a new 48 hours), with a notice to each customer, except a request from a customer who is still suspended. A conflict answers 409; sending it again is safe.")]
    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Restore(Guid id, NoteBody? body, [FromServices] ICommandHandler<RestoreStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RestoreStoreCommand(id, body?.Note, Actor), cancellationToken);

    [EndpointSummary("Close a store for good.")]
    [EndpointDescription("Who: staff with stores.manage. From any state but Closed, with a reason. Final: a closed store cannot be reopened.")]
    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Close(Guid id, ReasonBody body, [FromServices] ICommandHandler<CloseStoreCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new CloseStoreCommand(id, Required(body).Reason, Actor), cancellationToken);

    /// <summary>Suspends the store and its owner's account together (both or neither).</summary>
    [EndpointSummary("Suspend the store and its owner's account together.")]
    [EndpointDescription("Who: staff with stores.manage. Suspends the store and the owner account in one operation (both or neither); the owner's sessions end. Notifies the owner in the app with the reason (STR.Store.Suspended); it is read after the account is restored. The store's open purchase and booking requests go On Hold in the store transaction (their customers get a notice); the stock stays reserved.")]
    [HttpPost("{id:guid}/suspend-with-owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> SuspendWithOwner(Guid id, ReasonBody body, [FromServices] ICommandHandler<SuspendStoreAndOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SuspendStoreAndOwnerCommand(id, Required(body).Reason, Actor), cancellationToken);

    [EndpointSummary("Restore the store and its owner's account together.")]
    [EndpointDescription("Who: staff with stores.manage. Reactivates the owner account and restores the store (both or neither). Notifies the owner in the app (STR.Store.Restored). The store's requests On Hold go back to the status they had, in the store transaction, except a request from a customer who is still suspended (it stays On Hold until the customer is restored). If the store change does not commit after the account changed, the account change is undone (logged if that fails); sending the command again is safe.")]
    [HttpPost("{id:guid}/restore-with-owner")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> RestoreWithOwner(Guid id, NoteBody? body, [FromServices] ICommandHandler<RestoreStoreAndOwnerCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RestoreStoreAndOwnerCommand(id, body?.Note, Actor), cancellationToken);

    // ---- Settings -----------------------------------------------------------------------------------------------

    [EndpointSummary("Set what the store may publish.")]
    [EndpointDescription("Who: staff with stores.manage. Flags: Products=1, Services=2, Activities=4, Trips=8, Hotels=16, Restaurants=32, Courses=64 (sum them). Removing a flag hides the store's items of that kind publicly (they are not deleted). Body example: {\"capabilities\":69}.")]
    [HttpPut("{id:guid}/capabilities")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Capabilities(Guid id, CapabilitiesBody body, [FromServices] ICommandHandler<ChangeStoreCapabilitiesCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeStoreCapabilitiesCommand(id, Required(body).Capabilities, Actor), cancellationToken);

    [EndpointSummary("Allow or forbid 360° photos for the store.")]
    [EndpointDescription("Who: staff with stores.manage. When off, panorama photos are refused and hidden publicly.")]
    [HttpPut("{id:guid}/360-media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Panorama(Guid id, AllowedBody body, [FromServices] ICommandHandler<SetStore360MediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStore360MediaCommand(id, Required(body).Allowed), cancellationToken);

    [EndpointSummary("Move the store to another category.")]
    [EndpointDescription("Who: staff with stores.manage. Keeps the store's capabilities; drops a direct contact the new category does not allow.")]
    [HttpPut("{id:guid}/category")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Category(Guid id, CategoryBody body, [FromServices] ICommandHandler<ChangeStoreCategoryCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeStoreCategoryCommand(id, Required(body).CategoryId, Actor), cancellationToken);

    /// <summary>Refused once the store has products (their prices are in the old currency).</summary>
    [EndpointSummary("Change the store currency.")]
    [EndpointDescription("Who: staff with stores.manage. Refused (409) once the store has products, because their prices are in the old currency.")]
    [HttpPut("{id:guid}/currency")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Currency(Guid id, CurrencyBody body, [FromServices] ICommandHandler<ChangeStoreCurrencyCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ChangeStoreCurrencyCommand(id, Required(body).Currency, Actor), cancellationToken);

    [EndpointSummary("Set or clear the store's direct contact.")]
    [EndpointDescription("Who: staff with stores.manage. Phone and address shown publicly; only categories that allow it (police, hospitals…) may have one.")]
    [HttpPut("{id:guid}/direct-contact")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> DirectContact(Guid id, ContactBody body, [FromServices] ICommandHandler<SetStoreDirectContactCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStoreDirectContactCommand(id, Required(body).Phone, body.Address, Actor), cancellationToken);

    [EndpointSummary("Set or clear the store location.")]
    [EndpointDescription("Who: staff with stores.manage. Latitude, longitude and an optional address; applies without approval.")]
    [HttpPut("{id:guid}/location")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Location(Guid id, LocationBody body, [FromServices] ICommandHandler<SetStoreLocationCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStoreLocationCommand(id, Required(body).Latitude, body.Longitude, body.Address, Actor), cancellationToken);

    [EndpointSummary("Publish or hide the store's written address.")]
    [EndpointDescription("Who: staff with stores.manage. The address is optional and hidden by default: approving the profile does not publish it, and a new or removed address (by staff or the owner) hides it again. Public store pages show the written address only while it is published; the map pin is not affected. Body example: {\"published\":true}. Publishing a store with no written address answers 409 STR.Location.AddressMissing.")]
    [HttpPut("{id:guid}/address-visibility")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> AddressVisibility(Guid id, AddressVisibilityBody body, [FromServices] ICommandHandler<SetStoreAddressVisibilityCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStoreAddressVisibilityCommand(id, Required(body).Published, Actor), cancellationToken);

    [EndpointSummary("Set the profile of a store that has no owner.")]
    [EndpointDescription("Who: staff with stores.manage. For a store with no owner yet: the name/description in every language the platform offers (iso code to text) and the source language. Applied at once and kept in the revision history (a waiting revision is approved with these texts). A store with an owner answers 409 STR.Profile.StoreHasOwner: its profile changes come from the owner. Body example: {\"sourceLanguage\":\"ar\",\"names\":{\"ar\":\"…\",\"en\":\"…\",\"ru\":\"…\"},\"descriptions\":null}.")]
    [HttpPut("{id:guid}/profile")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Profile(Guid id, StaffProfileBody body, [FromServices] ICommandHandler<SetStoreProfileCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new SetStoreProfileCommand(id, Required(body).SourceLanguage, body.Names, body.Descriptions, Actor), cancellationToken);

    // ---- Review -------------------------------------------------------------------------------------------------

    /// <summary>Approves a profile edit with the texts in every offered language (iso code → text).</summary>
    [EndpointSummary("Approve a waiting profile edit with all translations.")]
    [EndpointDescription("Who: staff with stores.manage. The body carries the name/description in every language the platform offers (iso code to text); missing languages answer 400. The revision id guards against approving a revision that was replaced meanwhile (409). The approved profile becomes the public one. Notifies the store owner in the app (STR.Profile.Approved).")]
    [HttpPost("{id:guid}/profile-revisions/{revisionId:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> ApproveProfile(Guid id, Guid revisionId, TranslationsBody body, [FromServices] ICommandHandler<ApproveStoreProfileCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ApproveStoreProfileCommand(id, revisionId, Required(body).Names, body.Descriptions, Actor), cancellationToken);

    [EndpointSummary("Reject a waiting profile edit.")]
    [EndpointDescription("Who: staff with stores.manage. With a reason the merchant sees; the current approved profile stays visible. Notifies the store owner in the app with the reason (STR.Profile.Rejected).")]
    [HttpPost("{id:guid}/profile-revisions/{revisionId:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> RejectProfile(Guid id, Guid revisionId, ReasonBody body, [FromServices] ICommandHandler<RejectStoreProfileCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RejectStoreProfileCommand(id, revisionId, Required(body).Reason, Actor), cancellationToken);

    [EndpointSummary("Approve a waiting store photo.")]
    [EndpointDescription("Who: staff with stores.manage. The photo becomes public; an approved logo or cover replaces the previous one. Notifies the store owner in the app (STR.Media.Approved).")]
    [HttpPost("{id:guid}/media/{mediaId:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> ApproveMedia(Guid id, Guid mediaId, [FromServices] ICommandHandler<ApproveStoreMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ApproveStoreMediaCommand(id, mediaId, Actor), cancellationToken);

    [EndpointSummary("Reject a waiting store photo.")]
    [EndpointDescription("Who: staff with stores.manage. With a reason; the photo stays hidden and the merchant can change or remove it. Notifies the store owner in the app with the reason (STR.Media.Rejected).")]
    [HttpPost("{id:guid}/media/{mediaId:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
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

public sealed record AddressVisibilityBody(bool Published);

public sealed record StaffProfileBody(string SourceLanguage, IReadOnlyDictionary<string, string> Names, IReadOnlyDictionary<string, string>? Descriptions);
