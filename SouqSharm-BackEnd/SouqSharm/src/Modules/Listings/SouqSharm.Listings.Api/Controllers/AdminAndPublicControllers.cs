using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Catalog;
using SouqSharm.Listings.Application.Categories;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Products;
using SouqSharm.Listings.Application.Stock;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Api.Controllers;

/// <summary>Team: the product review queue and decisions. Approval takes the version the reviewer saw (409 if it changed).</summary>
[Route("api/admin/products")]
[RequirePermission(StaffPermissions.CatalogManage)]
public sealed class AdminProductsController : ListingsControllerBase
{
    [HttpGet("pending")]
    [ProducesResponseType<PagedList<ProductListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Pending([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListPendingProductsQuery, PagedList<ProductListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListPendingProductsQuery(PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetProductQuery, ProductDetailsResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetProductQuery(id), cancellationToken);

    /// <summary>The texts in every offered language (iso code → text); features in the same order as the merchant's.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Approve(Guid id, ApproveProductBody body, [FromServices] ICommandHandler<ApproveProductCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ApproveProductCommand(id, body.Version, body.Names, body.Descriptions, body.Features, Me), cancellationToken);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Reject(Guid id, VersionedReasonBody body, [FromServices] ICommandHandler<RejectProductCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new RejectProductCommand(id, body.Version, body.Reason, Me), cancellationToken);
    }
}

/// <summary>Team: offers waiting for approval.</summary>
[Route("api/admin/offers")]
[RequirePermission(StaffPermissions.CatalogManage)]
public sealed class AdminOffersController : ListingsControllerBase
{
    [HttpGet("pending")]
    [ProducesResponseType<PagedList<OfferListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Pending([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListPendingOffersQuery, PagedList<OfferListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListPendingOffersQuery(PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Approve(Guid id, VersionBody body, [FromServices] ICommandHandler<ApproveOfferCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ApproveOfferCommand(id, body.Version, Me), cancellationToken);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Reject(Guid id, VersionedReasonBody body, [FromServices] ICommandHandler<RejectOfferCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new RejectOfferCommand(id, body.Version, body.Reason, Me), cancellationToken);
    }
}

/// <summary>Team: product categories (a tree; a category can be turned off).</summary>
[Route("api/admin/product-categories")]
[RequirePermission(StaffPermissions.CatalogManage)]
public sealed class AdminProductCategoriesController : ListingsControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProductCategoryNode>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Tree([FromServices] IQueryHandler<ListProductCategoriesQuery, IReadOnlyList<ProductCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListProductCategoriesQuery(IncludeInactive: true), cancellationToken);

    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateProductCategoryCommand command, [FromServices] ICommandHandler<CreateProductCategoryCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken).ConfigureAwait(false);
        return FromResult(result, id => Created($"/api/admin/product-categories/{id}", new CreatedId(id)));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Update(Guid id, ProductCategoryBody body, [FromServices] ICommandHandler<UpdateProductCategoryCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new UpdateProductCategoryCommand(id, body.Names, body.IsActive), cancellationToken);
    }
}

/// <summary>Team: pull the stock of one store from its external inventory source.</summary>
[Route("api/admin/stores/{storeId:guid}/inventory-sync")]
[RequirePermission(StaffPermissions.StockManage)]
public sealed class AdminInventoryController : ListingsControllerBase
{
    [HttpPost]
    [ProducesResponseType<StockUpdateResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sync(Guid storeId, SyncBody body, [FromServices] ICommandHandler<SyncInventoryCommand, StockUpdateResult> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new SyncInventoryCommand(storeId, body.Source), cancellationToken).ConfigureAwait(false);
        return FromResult(result, value => Ok(value));
    }
}

/// <summary>Public catalog (no sign-in): products, categories and the offers section.</summary>
[Route("api")]
[AllowAnonymous]
public sealed class PublicCatalogController : ListingsControllerBase
{
    /// <summary>Sort: "newest" (default), "price" or "-price". A category includes its sub-categories.</summary>
    [HttpGet("products")]
    [ProducesResponseType<PagedList<CatalogProductItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Browse(
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? storeId,
        [FromQuery] string? search,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] string? sort,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<BrowseProductsQuery, PagedList<CatalogProductItem>> handler,
        CancellationToken cancellationToken) =>
        Ask(handler, new BrowseProductsQuery(categoryId, storeId, search, minPrice, maxPrice, sort, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [HttpGet("products/{id:guid}")]
    [ProducesResponseType<PublicProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Product(Guid id, [FromServices] IQueryHandler<GetPublicProductQuery, PublicProductResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetPublicProductQuery(id), cancellationToken);

    [HttpGet("product-categories")]
    [ProducesResponseType<IReadOnlyList<ProductCategoryNode>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Categories([FromServices] IQueryHandler<ListProductCategoriesQuery, IReadOnlyList<ProductCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListProductCategoriesQuery(IncludeInactive: false), cancellationToken);

    [HttpGet("offers")]
    [ProducesResponseType<PagedList<ActiveOfferItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Offers([FromQuery] Guid? categoryId, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListActiveOffersQuery, PagedList<ActiveOfferItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListActiveOffersQuery(categoryId, PageOf(page), SizeOf(pageSize)), cancellationToken);
}

public sealed record ApproveProductBody(
    uint Version,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string>? Descriptions,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? Features);

public sealed record VersionBody(uint Version);

public sealed record VersionedReasonBody(uint Version, string Reason);

public sealed record ProductCategoryBody(IReadOnlyDictionary<string, string> Names, bool IsActive);

public sealed record SyncBody(string Source);
