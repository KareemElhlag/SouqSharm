using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Domain.Products;

namespace SouqSharm.Listings.Application.Common;

/// <summary>
/// Stock is read and written under a row lock on the product (inside a transaction): the root row is locked and
/// re-read, then every variant is re-read, so two buyers of the last piece are served one after the other.
/// Callers lock products in id order to avoid deadlocks.
/// </summary>
internal static class ProductLocks
{
    public static async Task LockAsync(IListingsUnitOfWork unitOfWork, Product product, CancellationToken cancellationToken)
    {
        await unitOfWork.LockForUpdateAsync(product, cancellationToken: cancellationToken).ConfigureAwait(false);
        foreach (var variant in product.Variants)
        {
            await unitOfWork.ReloadAsync(variant, cancellationToken).ConfigureAwait(false);
        }
    }
}
