using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Contracts;

namespace SouqSharm.Listings.Application.Catalog;

/// <summary><see cref="IStoreListings"/> for Stores (currency changes).</summary>
public sealed class StoreListings(IProductQueries queries) : IStoreListings
{
    public Task<bool> HasProductsAsync(Guid storeId, CancellationToken cancellationToken = default) =>
        queries.AnyForStoreAsync(storeId, cancellationToken);
}
