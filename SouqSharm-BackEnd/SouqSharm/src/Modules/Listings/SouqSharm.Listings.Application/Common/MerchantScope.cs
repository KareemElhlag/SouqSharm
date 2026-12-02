using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Common;

/// <summary>
/// The merchant's store always comes from the account link, never from the request. A product of another store
/// answers "not found" (no hint that it exists).
/// </summary>
internal static class MerchantScope
{
    public static async Task<Result<StoreInfo>> StoreAsync(IStoreDirectory stores, Guid merchantId, CancellationToken cancellationToken)
    {
        var store = await stores.GetByOwnerAsync(merchantId, cancellationToken).ConfigureAwait(false);
        return store is null ? ListingErrors.StoreNotLinked : store;
    }

    public static async Task<Result<(StoreInfo Store, Product Product)>> ProductAsync(
        IStoreDirectory stores,
        IProductRepository products,
        Guid merchantId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        var store = await StoreAsync(stores, merchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return store.Error;
        }

        var product = await products.GetByIdAsync(new ProductId(productId), cancellationToken).ConfigureAwait(false);
        if (product is null || product.StoreId != store.Value.StoreId)
        {
            return ListingErrors.ProductNotFound;
        }

        return (store.Value, product);
    }
}
