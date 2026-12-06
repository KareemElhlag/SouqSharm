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
    [EndpointSummary("Create a product (Pending).")]
    [EndpointDescription("Who: merchants whose store holds the Products capability (403 otherwise). Texts in one source language, a price in the store currency, optional barcode and SKU, and an initial stock (logged as a manual stock change). The product waits for the team before it shows. Body example: {\"categoryId\":\"…\",\"sourceLanguage\":\"ar\",\"name\":\"قميص\",\"price\":250,\"initialStock\":10}.")]
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(CreateProductBody body, [FromServices] ICommandHandler<CreateProductCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var command = new CreateProductCommand(Me, body.CategoryId, body.SourceLanguage, body.Name, body.Description, body.Features, body.Price, body.Barcode, body.Sku, body.InitialStock);
        return FromResult(await handler.HandleAsync(command, cancellationToken), id => Created($"/api/merchant/products/{id}", new CreatedId(id)));
    }

    /// <summary>State: Pending, Approved, Rejected or Archived (empty = all).</summary>
    [EndpointSummary("List my products.")]
    [EndpointDescription("Who: merchants. Products of the merchant's store, optionally by state: Pending, Approved, Rejected or Archived.")]
    [HttpGet]
    [ProducesResponseType<PagedList<ProductListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> List([FromQuery] string? state, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyProductsQuery, PagedList<ProductListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyProductsQuery(Me, state, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Get one of my products.")]
    [EndpointDescription("Who: merchants. Another store's product answers 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetMyProductQuery, ProductDetailsResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetMyProductQuery(Me, id), cancellationToken);

    [EndpointSummary("Update my product's texts, category, price and codes.")]
    [EndpointDescription("Who: merchants. Any change sends an approved product back to Pending (hidden until approved again). Texts stay in the product's source language; the price stays in the store currency.")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Update(Guid id, UpdateProductBody body, [FromServices] ICommandHandler<UpdateProductCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateProductCommand(Me, id, body.CategoryId, body.Name, body.Description, body.Features, body.Price, body.Barcode, body.Sku), cancellationToken);
    }

    [EndpointSummary("Add a color/size variant.")]
    [EndpointDescription("Who: merchants. At least a color or a size, unique per product, optional SKU and initial stock (logged). Refused while the product still has base stock. Sends the product back to Pending.")]
    [HttpPost("{id:guid}/variants")]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddVariant(Guid id, VariantBody body, [FromServices] ICommandHandler<AddVariantCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new AddVariantCommand(Me, id, body.Color, body.Size, body.Sku, body.InitialStock), cancellationToken);
        return FromResult(result, variantId => Created($"/api/merchant/products/{id}", new CreatedId(variantId)));
    }

    [EndpointSummary("Change a variant's color, size or SKU.")]
    [EndpointDescription("Who: merchants. Its stock stays; the product goes back to Pending.")]
    [HttpPut("{id:guid}/variants/{variantId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateVariant(Guid id, Guid variantId, VariantBody body, [FromServices] ICommandHandler<UpdateVariantCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateVariantCommand(Me, id, variantId, body.Color, body.Size, body.Sku), cancellationToken);
    }

    [EndpointSummary("Remove a variant.")]
    [EndpointDescription("Who: merchants. Refused while the variant has stock (409). Sends the product back to Pending.")]
    [HttpDelete("{id:guid}/variants/{variantId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> RemoveVariant(Guid id, Guid variantId, [FromServices] ICommandHandler<RemoveVariantCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveVariantCommand(Me, id, variantId), cancellationToken);

    [EndpointSummary("Add a paid extra (gift wrap, engraving…).")]
    [EndpointDescription("Who: merchants. Name in the source language and a price (0 or more) in the store currency; sends the product back to Pending.")]
    [HttpPost("{id:guid}/extras")]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddExtra(Guid id, ExtraBody body, [FromServices] ICommandHandler<AddExtraCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new AddExtraCommand(Me, id, body.Name, body.Price), cancellationToken);
        return FromResult(result, extraId => Created($"/api/merchant/products/{id}", new CreatedId(extraId)));
    }

    [EndpointSummary("Change an extra or switch its availability.")]
    [EndpointDescription("Who: merchants. Changing the name or price sends the product back to Pending; switching availability alone does not.")]
    [HttpPut("{id:guid}/extras/{extraId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateExtra(Guid id, Guid extraId, ExtraBody body, [FromServices] ICommandHandler<UpdateExtraCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateExtraCommand(Me, id, extraId, body.Name, body.Price, body.IsAvailable ?? true), cancellationToken);
    }

    [EndpointSummary("Remove an extra.")]
    [EndpointDescription("Who: merchants. Sends the product back to Pending.")]
    [HttpDelete("{id:guid}/extras/{extraId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> RemoveExtra(Guid id, Guid extraId, [FromServices] ICommandHandler<RemoveExtraCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveExtraCommand(Me, id, extraId), cancellationToken);

    /// <summary>Adds a photo from an upload (POST api/files, purpose "product-media").</summary>
    [EndpointSummary("Add a photo to my product.")]
    [EndpointDescription("Who: merchants. Uses an upload key from POST /api/files (purpose product-media), claimed for the merchant; at most 20 photos; 360° needs the store flag. Sends the product back to Pending.")]
    [HttpPost("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> AddMedia(Guid id, ProductMediaBody body, [FromServices] ICommandHandler<AddProductMediaCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new AddProductMediaCommand(Me, id, body.FileKey, body.Kind, body.SortOrder), cancellationToken);
    }

    [EndpointSummary("Remove a photo from my product.")]
    [EndpointDescription("Who: merchants. Query: fileKey. The file is released for clean-up; the product goes back to Pending.")]
    [HttpDelete("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> RemoveMedia(Guid id, [FromQuery] string fileKey, [FromServices] ICommandHandler<RemoveProductMediaCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new RemoveProductMediaCommand(Me, id, fileKey), cancellationToken);

    [EndpointSummary("Archive (delete) my product.")]
    [EndpointDescription("Who: merchants. Hidden for good and locked; kept for past orders.")]
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Archive(Guid id, [FromServices] ICommandHandler<ArchiveProductCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new ArchiveProductCommand(Me, id), cancellationToken);

    /// <summary>Back from the archive; waits for the team before it shows again.</summary>
    [EndpointSummary("Bring my product back from the archive.")]
    [EndpointDescription("Who: merchants. It goes back to Pending and waits for the team before it shows again.")]
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Unarchive(Guid id, [FromServices] ICommandHandler<UnarchiveProductCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new UnarchiveProductCommand(Me, id), cancellationToken);

    [EndpointSummary("Read my product's stock log.")]
    [EndpointDescription("Who: merchants. Every stock change (manual, file, integration, orders) with the quantity after it, source, reference, actor and time, newest first.")]
    [HttpGet("{id:guid}/stock-movements")]
    [ProducesResponseType<PagedList<StockMovementItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
