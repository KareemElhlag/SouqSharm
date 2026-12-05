using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Catalog;

/// <summary>
/// GET api/products: approved products of stores that can sell, filtered by category (with its sub-categories), store,
/// text, price; sorted "newest" (default), "price" or "-price". Prices are in each store's currency, with today's offer.
/// </summary>
public sealed record BrowseProductsQuery(
    Guid? CategoryId,
    Guid? StoreId,
    string? Search,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Sort,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedList<CatalogProductItem>>;

/// <summary>GET api/products/{id}: a visible product as customers see it.</summary>
public sealed record GetPublicProductQuery(Guid ProductId) : IQuery<PublicProductResponse>;

/// <summary>GET api/product-categories (active only) and api/admin/product-categories (all): the category tree.</summary>
public sealed record ListProductCategoriesQuery(bool IncludeInactive) : IQuery<IReadOnlyList<ProductCategoryNode>>;

public sealed record CatalogProductItem(
    Guid Id,
    Guid StoreId,
    Guid CategoryId,
    IReadOnlyDictionary<string, string> Name,
    decimal Price,
    decimal Discount,
    decimal FinalPrice,
    string Currency,
    bool InStock,
    string? ImageUrl);

public sealed record PublicVariant(Guid Id, string? Color, string? Size, bool InStock);

public sealed record PublicExtra(Guid Id, IReadOnlyDictionary<string, string> Name, decimal Price);

public sealed record PublicProductResponse(
    Guid Id,
    Guid StoreId,
    Guid CategoryId,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string>? Description,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Features,
    decimal Price,
    decimal Discount,
    decimal FinalPrice,
    string Currency,
    bool InStock,
    IReadOnlyList<PublicVariant> Variants,
    IReadOnlyList<PublicExtra> Extras,
    IReadOnlyList<MediaResponseView> Media);

public sealed record MediaResponseView(string Kind, int SortOrder, string? Url);

public sealed record ProductCategoryNode(Guid Id, string Slug, IReadOnlyDictionary<string, string> Name, bool IsActive, IReadOnlyList<ProductCategoryNode> Children);

internal static class CategoryTree
{
    /// <summary>The category and every category below it.</summary>
    public static IReadOnlyCollection<ProductCategoryId> WithDescendants(IReadOnlyList<ProductCategory> all, ProductCategoryId root)
    {
        var result = new HashSet<ProductCategoryId> { root };
        var added = true;
        while (added)
        {
            added = false;
            foreach (var category in all.Where(c => c.ParentId is { } parent && result.Contains(parent) && !result.Contains(c.Id)))
            {
                result.Add(category.Id);
                added = true;
            }
        }

        return result;
    }
}

internal sealed class BrowseProductsHandler(
    IProductQueries queries,
    IProductCategoryRepository categories,
    IProductRepository products,
    IProductPricing pricing,
    IStoreDirectory stores,
    IStoredObjects files,
    IClock clock) : IQueryHandler<BrowseProductsQuery, PagedList<CatalogProductItem>>
{
    public async Task<Result<PagedList<CatalogProductItem>>> HandleAsync(BrowseProductsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        IReadOnlyCollection<ProductCategoryId> categoryIds = [];
        if (query.CategoryId is { } categoryId)
        {
            var all = await categories.ListAsync(cancellationToken).ConfigureAwait(false);
            categoryIds = CategoryTree.WithDescendants(all, new ProductCategoryId(categoryId));
        }

        var search = query.Search?.Trim().ToLowerInvariant();
        var filter = new CatalogFilter(
            categoryIds,
            query.StoreId,
            string.IsNullOrEmpty(search) ? null : search[..Math.Min(search.Length, 100)],
            query.MinPrice,
            query.MaxPrice,
            query.Sort?.Trim().ToLowerInvariant());
        var page = await queries.BrowseAsync(filter, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);

        // Store status lives in Stores: drop stores that cannot sell right now (the page may come back shorter).
        var selling = (await stores.GetManyAsync(page.Items.Select(i => i.StoreId).Distinct().ToList(), cancellationToken).ConfigureAwait(false))
            .Where(s => s.CanSellProducts)
            .Select(s => s.StoreId)
            .ToHashSet();
        var shown = page.Items.Where(i => selling.Contains(i.StoreId)).ToList();

        var loaded = await products.ListByIdsAsync(shown.Select(i => new ProductId(i.Id)).ToList(), cancellationToken).ConfigureAwait(false);
        var discounts = await pricing.DiscountsAsync(loaded, clock.UtcNow, cancellationToken).ConfigureAwait(false);
        var urls = files.ReadUrls(shown.Where(i => i.ImageKey is not null).Select(i => i.ImageKey!).ToList());

        var items = shown.Select(i =>
        {
            var discount = discounts.TryGetValue(new ProductId(i.Id), out var off) ? off.Amount : 0m;
            return new CatalogProductItem(
                i.Id,
                i.StoreId,
                i.CategoryId,
                ListingTexts.ToIso(i.Content.Name)!,
                i.Price,
                discount,
                i.Price - discount,
                i.Currency,
                i.Stock > 0,
                i.ImageKey is null ? null : urls.GetValueOrDefault(i.ImageKey));
        }).ToList();

        return new PagedList<CatalogProductItem>(items, new PageRequest(page.Page, page.PageSize), page.TotalCount);
    }
}

internal sealed class GetPublicProductHandler(
    IProductRepository products,
    IProductPricing pricing,
    IStoreDirectory stores,
    IStoredObjects files,
    IClock clock) : IQueryHandler<GetPublicProductQuery, PublicProductResponse>
{
    public async Task<Result<PublicProductResponse>> HandleAsync(GetPublicProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var product = await products.GetByIdAsync(new ProductId(query.ProductId), cancellationToken).ConfigureAwait(false);
        if (product is not { IsVisible: true })
        {
            return ListingErrors.ProductNotFound;
        }

        var store = await stores.GetAsync(product.StoreId, cancellationToken).ConfigureAwait(false);
        if (store is not { CanSellProducts: true })
        {
            return ListingErrors.ProductNotFound;
        }

        var discounts = await pricing.DiscountsAsync([product], clock.UtcNow, cancellationToken).ConfigureAwait(false);
        var discount = discounts.TryGetValue(product.Id, out var off) ? off.Amount : 0m;
        var media = product.Media
            .Where(m => store.Allows360Media || m.Kind != MediaKind.Panorama360)
            .OrderBy(m => m.SortOrder)
            .ToList();
        var urls = files.ReadUrls(media.Select(m => m.FileKey).ToList());

        return new PublicProductResponse(
            product.Id.Value,
            product.StoreId,
            product.CategoryId.Value,
            ListingTexts.ToIso(product.Content.Name)!,
            ListingTexts.ToIso(product.Content.Description),
            product.Content.Features.Select(f => ListingTexts.ToIso(f)!).ToList(),
            product.Price.Amount,
            discount,
            product.Price.Amount - discount,
            product.Price.Currency.Code,
            product.TotalStock > 0,
            product.Variants.Select(v => new PublicVariant(v.Id, v.Color, v.Size, v.Stock > 0)).ToList(),
            product.Extras.Where(e => e.IsAvailable).Select(e => new PublicExtra(e.Id, ListingTexts.ToIso(e.Name)!, e.Price.Amount)).ToList(),
            media.Select(m => new MediaResponseView(m.Kind == MediaKind.Panorama360 ? "panorama360" : "image", m.SortOrder, urls.GetValueOrDefault(m.FileKey))).ToList());
    }
}

internal sealed class ListProductCategoriesHandler(IProductCategoryRepository categories)
    : IQueryHandler<ListProductCategoriesQuery, IReadOnlyList<ProductCategoryNode>>
{
    public async Task<Result<IReadOnlyList<ProductCategoryNode>>> HandleAsync(ListProductCategoriesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var all = (await categories.ListAsync(cancellationToken).ConfigureAwait(false))
            .Where(c => query.IncludeInactive || c.IsActive)
            .ToList();

        // A sub-category whose parent is hidden is hidden too (it cannot be reached from the tree).
        IReadOnlyList<ProductCategoryNode> Children(ProductCategoryId? parent) => all
            .Where(c => c.ParentId == parent)
            .OrderBy(c => c.Slug, StringComparer.Ordinal)
            .Select(c => new ProductCategoryNode(c.Id.Value, c.Slug, ListingTexts.ToIso(c.Name)!, c.IsActive, Children(c.Id)))
            .ToList();

        return Result.Success(Children(null));
    }
}
