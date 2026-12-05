using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Domain.Products;

namespace SouqSharm.Listings.Application.Catalog;

/// <summary><see cref="IProductDirectory"/> for Reviews.</summary>
public sealed class ProductDirectory(IProductRepository products) : IProductDirectory
{
    public async Task<ProductInfo?> GetAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await products.GetByIdAsync(new ProductId(productId), cancellationToken).ConfigureAwait(false);
        return product is null ? null : new ProductInfo(product.Id.Value, product.StoreId, product.IsVisible);
    }
}
