using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary><see cref="IStoreDirectory"/> for Listings, Reviews and Commerce.</summary>
public sealed class StoreDirectory(IStoreRepository stores) : IStoreDirectory
{
    public async Task<StoreInfo?> GetAsync(Guid storeId, CancellationToken cancellationToken = default)
    {
        var store = await stores.GetByIdAsync(new StoreId(storeId), cancellationToken).ConfigureAwait(false);
        return store is null ? null : StoreViews.Info(store);
    }

    public async Task<StoreInfo?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var store = await stores.GetByOwnerAsync(userId, cancellationToken).ConfigureAwait(false);
        return store is null ? null : StoreViews.Info(store);
    }

    public async Task<IReadOnlyList<StoreInfo>> GetManyAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storeIds);
        var list = await stores.ListByIdsAsync(storeIds.Select(id => new StoreId(id)).ToList(), cancellationToken).ConfigureAwait(false);
        return list.Select(StoreViews.Info).ToList();
    }
}
