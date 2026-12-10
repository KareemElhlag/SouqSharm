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
    [EndpointSummary("List products waiting for review.")]
    [EndpointDescription("Who: staff with catalog.manage. Products in Pending (not archived), oldest submission first, with the version to send back when deciding.")]
    [HttpGet("pending")]
    [ProducesResponseType<PagedList<ProductListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Pending([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListPendingProductsQuery, PagedList<ProductListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListPendingProductsQuery(PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("List every product for the team.")]
    [EndpointDescription("Who: staff with catalog.manage. Every product in any state: state=Pending|Approved|Rejected|Archived (empty = all; an unknown value answers 400), storeId, categoryId and text search (max 100 chars). Newest first with a stable order; paged (pageSize max 100). The review queue stays at /api/admin/products/pending.")]
    [HttpGet]
    [ProducesResponseType<PagedList<ProductListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> List(
        [FromQuery] string? state,
        [FromQuery] Guid? storeId,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListAllProductsQuery, PagedList<ProductListItem>> handler,
        CancellationToken cancellationToken) =>
        Ask(handler, new ListAllProductsQuery(state, storeId, categoryId, search, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Get one product for review.")]
    [EndpointDescription("Who: staff with catalog.manage. Full product: texts, price, codes, variants with stock, extras, photos (signed URLs), approval state and version.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetProductQuery, ProductDetailsResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetProductQuery(id), cancellationToken);

    /// <summary>The texts in every offered language (iso code → text); features in the same order as the merchant's.</summary>
    [EndpointSummary("Approve a product with all translations.")]
    [EndpointDescription("Who: staff with catalog.manage. Body: the version the reviewer saw (409 if the merchant changed the product since) and the names, descriptions and features in every offered language (features in the merchant's order; the description or a feature cannot be dropped). The product becomes visible when its store is Active with the Products capability. Notifies the store owner in the app (LST.Product.Approved).")]
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Approve(Guid id, ApproveProductBody body, [FromServices] ICommandHandler<ApproveProductCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ApproveProductCommand(id, body.Version, body.Names, body.Descriptions, body.Features, Me), cancellationToken);
    }

    [EndpointSummary("Reject a waiting product.")]
    [EndpointDescription("Who: staff with catalog.manage. Version guard (409) and a reason the merchant sees; the product stays hidden. Notifies the store owner in the app with the reason (LST.Product.Rejected).")]
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("List offers waiting for review.")]
    [EndpointDescription("Who: staff with catalog.manage. Discount offers in Pending, with their product, kind, value, period and version.")]
    [HttpGet("pending")]
    [ProducesResponseType<PagedList<OfferListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Pending([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListPendingOffersQuery, PagedList<OfferListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListPendingOffersQuery(PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("List every offer for the team.")]
    [EndpointDescription("Who: staff with catalog.manage. Every discount offer: state=Pending|Approved|Rejected|Cancelled (empty = all; an unknown value answers 400), storeId and productId. Newest submission first with a stable order; paged (pageSize max 100). The review queue stays at /api/admin/offers/pending.")]
    [HttpGet]
    [ProducesResponseType<PagedList<OfferListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> List(
        [FromQuery] string? state,
        [FromQuery] Guid? storeId,
        [FromQuery] Guid? productId,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListAllOffersQuery, PagedList<OfferListItem>> handler,
        CancellationToken cancellationToken) =>
        Ask(handler, new ListAllOffersQuery(state, storeId, productId, PageOf(page), SizeOf(pageSize)), cancellationToken);

    [EndpointSummary("Approve a discount offer.")]
    [EndpointDescription("Who: staff with catalog.manage. Version guard (409). The discount applies to the product's price only inside the offer period. Notifies the store owner in the app (LST.Offer.Approved).")]
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Approve(Guid id, VersionBody body, [FromServices] ICommandHandler<ApproveOfferCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ApproveOfferCommand(id, body.Version, Me), cancellationToken);
    }

    [EndpointSummary("Reject a discount offer.")]
    [EndpointDescription("Who: staff with catalog.manage. Version guard (409) and a reason; the product keeps selling at the full price. Notifies the store owner in the app with the reason (LST.Offer.Rejected).")]
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("Get the product category tree (team).")]
    [EndpointDescription("Who: staff with catalog.manage. Every category, active or not, as a tree.")]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProductCategoryNode>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Tree([FromServices] IQueryHandler<ListProductCategoriesQuery, IReadOnlyList<ProductCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListProductCategoriesQuery(IncludeInactive: true), cancellationToken);

    [EndpointSummary("Create a product category.")]
    [EndpointDescription("Who: staff with catalog.manage. Slug (unique), names per language and an optional parent (one tree). A taken slug answers 409.")]
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateProductCategoryCommand command, [FromServices] ICommandHandler<CreateProductCategoryCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken).ConfigureAwait(false);
        return FromResult(result, id => Created($"/api/admin/product-categories/{id}", new CreatedId(id)));
    }

    [EndpointSummary("Rename or turn a product category on/off.")]
    [EndpointDescription("Who: staff with catalog.manage. An inactive category takes no new products; existing products stay where they are.")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("Pull a store's stock from its inventory source.")]
    [EndpointDescription("Who: staff with stock.manage. Reads quantities per SKU from the named external source (ERP/POS integration) and applies them through the single stock command (logged with source and reference). Returns applied and unknown lines.")]
    [HttpPost]
    [ProducesResponseType<StockUpdateResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
    [EndpointSummary("Browse the public product catalog.")]
    [EndpointDescription("Who: anyone (anonymous). Approved, not archived products of stores that can sell (Active + Products), filtered by category (with sub-categories), store, text and price; sort newest (default), price or -price. Prices are in each store's currency, with today's approved offer.")]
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

    [EndpointSummary("Get a public product page.")]
    [EndpointDescription("Who: anyone (anonymous). A visible product with its texts, price and today's discount, availability, variants, available extras and photos (360° only when the store allows it). Hidden or unknown products answer 404.")]
    [HttpGet("products/{id:guid}")]
    [ProducesResponseType<PublicProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Product(Guid id, [FromServices] IQueryHandler<GetPublicProductQuery, PublicProductResponse> handler, CancellationToken cancellationToken) =>
        Ask(handler, new GetPublicProductQuery(id), cancellationToken);

    [EndpointSummary("List active product categories.")]
    [EndpointDescription("Who: anyone (anonymous). Active categories as a tree (a child of an inactive parent is hidden).")]
    [HttpGet("product-categories")]
    [ProducesResponseType<IReadOnlyList<ProductCategoryNode>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Categories([FromServices] IQueryHandler<ListProductCategoriesQuery, IReadOnlyList<ProductCategoryNode>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListProductCategoriesQuery(IncludeInactive: false), cancellationToken);

    [EndpointSummary("List running discount offers.")]
    [EndpointDescription("Who: anyone (anonymous). Approved offers inside their period on visible products of stores that can sell, soonest ending first, optionally by category.")]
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
