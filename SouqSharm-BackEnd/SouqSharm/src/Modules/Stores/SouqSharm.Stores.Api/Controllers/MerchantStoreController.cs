using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.Stores.Application.Stores;

namespace SouqSharm.Stores.Api.Controllers;

/// <summary>The merchant's own store (the store comes from the account link, never from the request).</summary>
[Route("api/merchant/store")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantStoreController : ApiControllerBase
{
    [EndpointSummary("Get my store.")]
    [EndpointDescription("Who: merchants. The store linked to the signed-in account (404 when none is linked yet), with its status, profile, pending edit, photos and settings.")]
    [HttpGet]
    [ProducesResponseType<StoreDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get([FromServices] IQueryHandler<GetMyStoreQuery, StoreDetailsResponse> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetMyStoreQuery(User.UserId()), cancellationToken), store => Ok(store));
    }

    /// <summary>Proposes a new name/description; it waits for the team, the approved one stays visible meanwhile.</summary>
    [EndpointSummary("Propose a new store name/description.")]
    [EndpointDescription("Who: merchants. Texts in one source language; the proposal waits for the team (202) while the approved profile stays visible. One proposal waits at a time.")]
    [HttpPut("profile")]
    [ProducesResponseType<SubmittedRevision>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SubmitProfile(
        SubmitProfileBody body,
        [FromServices] ICommandHandler<SubmitStoreProfileCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new SubmitStoreProfileCommand(User.UserId(), body.SourceLanguage, body.Name, body.Description), cancellationToken);
        return FromResult(result, id => Accepted(new SubmittedRevision(id)));
    }

    [EndpointSummary("Set my store location.")]
    [EndpointDescription("Who: merchants. Latitude, longitude and an optional address; applies immediately, without approval.")]
    [HttpPut("location")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetLocation(
        LocationBody body,
        [FromServices] ICommandHandler<SetMyStoreLocationCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new SetMyStoreLocationCommand(User.UserId(), body.Latitude, body.Longitude, body.Address), cancellationToken));
    }

    /// <summary>Adds a photo from an upload (POST api/files, purpose "store-media"). It waits for the team.</summary>
    [EndpointSummary("Add a photo to my store.")]
    [EndpointDescription("Who: merchants. Uses an upload key from POST /api/files (purpose store-media); role logo, cover or gallery. The photo waits for the team; a new logo/cover replaces one still waiting, the approved one stays visible meanwhile. 360° photos need the store flag.")]
    [HttpPost("media")]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddMedia(
        StoreMediaBody body,
        [FromServices] ICommandHandler<AddStoreMediaCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new AddStoreMediaCommand(User.UserId(), body.FileKey, body.Kind, body.Role, body.SortOrder), cancellationToken);
        return FromResult(result, id => Created("/api/merchant/store", new CreatedId(id)));
    }

    /// <summary>Changes a photo (file, kind, order); an approved photo goes back to Pending.</summary>
    [EndpointSummary("Change one of my store photos.")]
    [EndpointDescription("Who: merchants. Changes the file, kind or order; the photo goes back to Pending even if it was approved.")]
    [HttpPut("media/{mediaId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateMedia(
        Guid mediaId,
        StoreMediaBody body,
        [FromServices] ICommandHandler<UpdateStoreMediaCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new UpdateStoreMediaCommand(User.UserId(), mediaId, body.FileKey, body.Kind, body.SortOrder), cancellationToken));
    }

    [EndpointSummary("Remove one of my store photos.")]
    [EndpointDescription("Who: merchants. Removes the photo whatever its review state; the file is released for clean-up.")]
    [HttpDelete("media/{mediaId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveMedia(
        Guid mediaId,
        [FromServices] ICommandHandler<RemoveStoreMediaCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new RemoveStoreMediaCommand(User.UserId(), mediaId), cancellationToken));
    }
}

public sealed record SubmitProfileBody(string SourceLanguage, string Name, string? Description);

public sealed record SubmittedRevision(Guid RevisionId);

public sealed record LocationBody(double? Latitude, double? Longitude, string? Address);

/// <param name="Kind">"image" or "panorama360".</param>
/// <param name="Role">"logo", "cover" or "gallery" (ignored when updating).</param>
public sealed record StoreMediaBody(string FileKey, string? Kind, string? Role, int SortOrder);

public sealed record CreatedId(Guid Id);
