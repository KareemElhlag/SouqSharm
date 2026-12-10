using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Products;

internal sealed class GetProductHandler(IProductRepository products, IStoredObjects files) : IQueryHandler<GetProductQuery, ProductDetailsResponse>
{
    public async Task<Result<ProductDetailsResponse>> HandleAsync(GetProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var product = await products.GetByIdAsync(new ProductId(query.ProductId), cancellationToken).ConfigureAwait(false);
        return product is null ? Result.Failure<ProductDetailsResponse>(ListingErrors.ProductNotFound) : ProductViews.Details(product, files.ReadUrls(ProductFiles.Keys(product)));
    }
}

internal sealed class GetMyProductHandler(IStoreDirectory stores, IProductRepository products, IStoredObjects files) : IQueryHandler<GetMyProductQuery, ProductDetailsResponse>
{
    public async Task<Result<ProductDetailsResponse>> HandleAsync(GetMyProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var scope = await MerchantScope.ProductAsync(stores, products, query.MerchantId, query.ProductId, cancellationToken).ConfigureAwait(false);
        return scope.IsFailure ? Result.Failure<ProductDetailsResponse>(scope.Error) : ProductViews.Details(scope.Value.Product, files.ReadUrls(ProductFiles.Keys(scope.Value.Product)));
    }
}

internal sealed class ListMyProductsHandler(IStoreDirectory stores, IProductQueries queries) : IQueryHandler<ListMyProductsQuery, PagedList<ProductListItem>>
{
    public async Task<Result<PagedList<ProductListItem>>> HandleAsync(ListMyProductsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var store = await MerchantScope.StoreAsync(stores, query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return Result.Failure<PagedList<ProductListItem>>(store.Error);
        }

        return await queries.ListForStoreAsync(store.Value.StoreId, query.State, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListPendingProductsHandler(IProductQueries queries) : IQueryHandler<ListPendingProductsQuery, PagedList<ProductListItem>>
{
    public async Task<Result<PagedList<ProductListItem>>> HandleAsync(ListPendingProductsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await queries.ListPendingAsync(new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListAllProductsHandler(IProductQueries queries) : IQueryHandler<ListAllProductsQuery, PagedList<ProductListItem>>
{
    public async Task<Result<PagedList<ProductListItem>>> HandleAsync(ListAllProductsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!string.IsNullOrWhiteSpace(query.State) && !string.Equals(query.State.Trim(), "Archived", StringComparison.OrdinalIgnoreCase)
            && ListFilters.ParseEnum<ApprovalState>(query.State, "state").IsFailure)
        {
            return ListFilters.Invalid("state");
        }

        return await queries.ListAllAsync(
            query.State?.Trim(),
            query.StoreId,
            query.CategoryId,
            SearchText.Normalize(query.Search)?.ToLowerInvariant(),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken).ConfigureAwait(false);
    }
}

internal static class ProductViews
{
    public static ProductDetailsResponse Details(Product product, IReadOnlyDictionary<string, string>? urls = null) => new(
        product.Id.Value,
        product.StoreId,
        product.CategoryId.Value,
        product.Content.SourceLanguage.ToIsoCode(),
        ListingTexts.ToIso(product.Content.Name)!,
        ListingTexts.ToIso(product.Content.Description),
        product.Content.Features.Select(f => ListingTexts.ToIso(f)!).ToList(),
        product.Price.Amount,
        product.Price.Currency.Code,
        product.Barcode?.Value,
        product.Sku?.Value,
        product.TotalStock,
        product.Variants.Select(v => new VariantResponse(v.Id, v.Color, v.Size, v.Sku?.Value, v.Stock)).ToList(),
        product.Extras.Select(e => new ExtraResponse(e.Id, ListingTexts.ToIso(e.Name)!, e.Price.Amount, e.IsAvailable)).ToList(),
        product.Media.Select(m => new MediaResponse(m.FileKey, m.Kind == MediaKind.Panorama360 ? "panorama360" : "image", m.SortOrder, urls?.GetValueOrDefault(m.FileKey))).ToList(),
        product.Approval.State.ToString(),
        product.Approval.State == ApprovalState.Rejected ? product.Approval.LastReview?.Reason : null,
        product.IsArchived,
        product.Version);
}
