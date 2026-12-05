using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Products;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Api.Controllers;

/// <summary>
/// The merchant's products. The store comes from the account link; another store's product answers 404. Any content
/// change sends an approved product back to Pending (hidden) until the team approves again; stock does not.
/// </summary>
[Route("api/merchant/products")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantProductsController : ListingsControllerBase
{
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateProductBody body, [FromServices] ICommandHandler<CreateProductCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var command = new CreateProductCommand(Me, body.CategoryId, body.SourceLanguage, body.Name, body.Description, body.Features, body.Price, body.Barcode, body.Sku, body.InitialStock);
        return FromResult(await handler.HandleAsync(command, cancellationToken), id => Created($"/api/merchant/products/{id}", new CreatedId(id)));
    }

    /// <summary>State: Pending, Approved, Rejected or Archived (empty = all).</summary>
    [HttpGet]
    [ProducesResponseType<PagedList<ProductListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List([FromQuery] string? state, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyProductsQuery, PagedList<ProductListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyProductsQuery(Me, state, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetMyProductQuery, ProductDetailsResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetMyProductQuery(Me, id), cancellationToken);

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Update(Guid id, UpdateProductBody body, [FromServices] ICommandHandler<UpdateProductCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateProductCommand(Me, id, body.CategoryId, body.Name, body.Description, body.Features, body.Price, body.Barcode, body.Sku), cancellationToken);
    }

    [HttpPost("{id:guid}/variants")]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddVariant(Guid id, VariantBody body, [FromServices] ICommandHandler<AddVariantCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new AddVariantCommand(Me, id, body.Color, body.Size, body.Sku, body.InitialStock), cancellationToken);
        return FromResult(result, variantId => Created($"/api/merchant/products/{id}", new CreatedId(variantId)));
    }

    [HttpPut("{id:guid}/variants/{variantId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> UpdateVariant(Guid id, Guid variantId, VariantBody body, [FromServices] ICommandHandler<UpdateVariantCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateVariantCommand(Me, id, variantId, body.Color, body.Size, body.Sku), cancellationToken);
    }

    [HttpDelete("{id:guid}/variants/{variantId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RemoveVariant(Guid id, Guid variantId, [FromServices] ICommandHandler<RemoveVariantCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveVariantCommand(Me, id, variantId), cancellationToken);

    [HttpPost("{id:guid}/extras")]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddExtra(Guid id, ExtraBody body, [FromServices] ICommandHandler<AddExtraCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new AddExtraCommand(Me, id, body.Name, body.Price), cancellationToken);
        return FromResult(result, extraId => Created($"/api/merchant/products/{id}", new CreatedId(extraId)));
    }

    [HttpPut("{id:guid}/extras/{extraId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> UpdateExtra(Guid id, Guid extraId, ExtraBody body, [FromServices] ICommandHandler<UpdateExtraCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateExtraCommand(Me, id, extraId, body.Name, body.Price, body.IsAvailable ?? true), cancellationToken);
    }

    [HttpDelete("{id:guid}/extras/{extraId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RemoveExtra(Guid id, Guid extraId, [FromServices] ICommandHandler<RemoveExtraCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveExtraCommand(Me, id, extraId), cancellationToken);

    /// <summary>Adds a photo from an upload (POST api/files, purpose "product-media").</summary>
    [HttpPost("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> AddMedia(Guid id, ProductMediaBody body, [FromServices] ICommandHandler<AddProductMediaCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new AddProductMediaCommand(Me, id, body.FileKey, body.Kind, body.SortOrder), cancellationToken);
    }

    [HttpDelete("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RemoveMedia(Guid id, [FromQuery] string fileKey, [FromServices] ICommandHandler<RemoveProductMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveProductMediaCommand(Me, id, fileKey), cancellationToken);

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Archive(Guid id, [FromServices] ICommandHandler<ArchiveProductCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ArchiveProductCommand(Me, id), cancellationToken);

    /// <summary>Back from the archive; waits for the team before it shows again.</summary>
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Unarchive(Guid id, [FromServices] ICommandHandler<UnarchiveProductCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new UnarchiveProductCommand(Me, id), cancellationToken);

    [HttpGet("{id:guid}/stock-movements")]
    [ProducesResponseType<PagedList<StockMovementItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> StockMovements(Guid id, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListStockMovementsQuery, PagedList<StockMovementItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListStockMovementsQuery(Me, id, PageOf(page), pageSize <= 0 ? 50 : pageSize), cancellationToken);
}

public sealed record CreatedId(Guid Id);

public sealed record CreateProductBody(
    Guid CategoryId,
    string SourceLanguage,
    string Name,
    string? Description,
    IReadOnlyList<string>? Features,
    decimal Price,
    string? Barcode,
    string? Sku,
    int InitialStock);

public sealed record UpdateProductBody(Guid CategoryId, string Name, string? Description, IReadOnlyList<string>? Features, decimal Price, string? Barcode, string? Sku);

public sealed record VariantBody(string? Color, string? Size, string? Sku, int InitialStock);

public sealed record ExtraBody(string Name, decimal Price, bool? IsAvailable);

/// <param name="Kind">"image" or "panorama360" (needs the store's 360 flag).</param>
public sealed record ProductMediaBody(string FileKey, string? Kind, int SortOrder);
