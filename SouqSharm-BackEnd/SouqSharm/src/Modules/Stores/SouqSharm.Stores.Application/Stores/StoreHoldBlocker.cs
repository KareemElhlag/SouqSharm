using SouqSharm.Identity.Contracts;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>
/// <see cref="IHoldBlocker"/> for stores: a suspended store keeps its buyers' requests on hold when a buyer is restored.
/// Reads through the scoped Stores context, so inside restore-with-owner the store already set back to Active (not yet
/// committed) counts as not suspended.
/// </summary>
public sealed class StoreHoldBlocker(IStoreRepository stores) : IHoldBlocker
{
    public HoldSubject Subject => HoldSubject.Store;

    public async Task<IReadOnlySet<Guid>> BlockedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var found = await stores.ListByIdsAsync([.. ids.Select(id => new StoreId(id))], cancellationToken).ConfigureAwait(false);
        return found.Where(s => s.Status == StoreStatus.Suspended).Select(s => s.Id.Value).ToHashSet();
    }
}
