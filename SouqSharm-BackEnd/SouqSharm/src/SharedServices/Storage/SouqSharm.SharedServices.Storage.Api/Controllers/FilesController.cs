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

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Merchant)]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<UploadedFile>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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

    [HttpGet("mine")]
    [Authorize(Policy = AuthPolicies.Merchant)]
    [ProducesResponseType<IReadOnlyList<UploadedFile>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine(
        [FromServices] IQueryHandler<ListMyUploadsQuery, IReadOnlyList<UploadedFile>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListMyUploadsQuery(User.UserId()), cancellationToken), files => Ok(files));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthPolicies.Merchant)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromServices] ICommandHandler<DeleteMyUploadCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new DeleteMyUploadCommand(User.UserId(), id), cancellationToken));
    }

    /// <summary>The bytes behind a signed link from any response (store, product, my uploads).</summary>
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
