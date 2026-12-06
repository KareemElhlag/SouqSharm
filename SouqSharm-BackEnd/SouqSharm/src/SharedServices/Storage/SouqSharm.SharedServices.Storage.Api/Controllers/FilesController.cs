using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Application.Uploads;

namespace SouqSharm.SharedServices.Storage.Api.Controllers;

/// <summary>
/// Uploads: a merchant uploads an image for a purpose, gets its key, then sends the key when adding a store or product
/// photo. Reading goes through signed, expiring links (no sign-in, so &lt;img src&gt; works).
/// </summary>
[Route("api/files")]
public sealed class FilesController : ApiControllerBase
{
    private const long MaxRequestBytes = StorageSettings.HardMaxUploadBytes + (1024 * 1024);

    [EndpointSummary("Upload one image file.")]
    [EndpointDescription("Who: merchants. multipart/form-data with the file and its purpose (store-media, product-media or bookable-media). The real type is checked from the bytes (images only), at most 10 MB (Storage:MaxUploadBytes). The file stays 'uploaded' until a module claims it (store photo, product photo, bookable photo); unclaimed files are deleted by the hourly clean-up after Storage:UnclaimedHours. Rate limit 'uploads' (30 per minute per user). Returns the key to send to the module endpoint and a signed read URL.")]
    [HttpPost]
    [Authorize(Policy = AuthPolicies.Merchant)]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<UploadedFile>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Upload(
        [FromForm] UploadFileForm form,
        [FromServices] ICommandHandler<UploadFileCommand, UploadedFile> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(handler);

        var stream = form.File?.OpenReadStream();
        await using (stream)
        {
            var result = await handler.HandleAsync(
                new UploadFileCommand(User.UserId(), form.Purpose, form.File?.FileName, stream),
                cancellationToken);
            return FromResult(result, file => Created($"/api/files/{file.Id}", file));
        }
    }

    [EndpointSummary("List my uploaded files.")]
    [EndpointDescription("Who: merchants. The account's uploads: id, key, purpose, file name, content type, size, creation time and a signed read URL.")]
    [HttpGet("mine")]
    [Authorize(Policy = AuthPolicies.Merchant)]
    [ProducesResponseType<IReadOnlyList<UploadedFile>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Mine(
        [FromServices] IQueryHandler<ListMyUploadsQuery, IReadOnlyList<UploadedFile>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListMyUploadsQuery(User.UserId()), cancellationToken), files => Ok(files));
    }

    [EndpointSummary("Delete one of my uploads.")]
    [EndpointDescription("Who: merchants, for their own uploads (404 otherwise). Refused with 409 while the file is attached to a store, product or bookable: remove it there first.")]
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthPolicies.Merchant)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromServices] ICommandHandler<DeleteMyUploadCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new DeleteMyUploadCommand(User.UserId(), id), cancellationToken));
    }

    /// <summary>The bytes behind a signed link from any response (store, product, my uploads).</summary>
    [EndpointSummary("Read a stored file through a signed link.")]
    [EndpointDescription("Who: anyone holding a signed link (anonymous). Links come from API responses (exp and sig query values); an expired or tampered link answers 404, like a missing file.")]
    [HttpGet("content/{**key}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Read(
        string key,
        [FromQuery] long exp,
        [FromQuery] string? sig,
        [FromServices] IQueryHandler<OpenObjectQuery, ObjectContent> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new OpenObjectQuery(key, exp, sig), cancellationToken);
        if (result.IsFailure)
        {
            return Failure(result.Error);
        }

        Response.Headers.CacheControl = "private, max-age=300";
        return File(result.Value.Content, result.Value.ContentType);
    }
}

/// <param name="File">The image (jpeg, png or webp).</param>
/// <param name="Purpose">"store-media" or "product-media".</param>
public sealed class UploadFileForm
{
    public IFormFile? File { get; set; }

    public string? Purpose { get; set; }
}
