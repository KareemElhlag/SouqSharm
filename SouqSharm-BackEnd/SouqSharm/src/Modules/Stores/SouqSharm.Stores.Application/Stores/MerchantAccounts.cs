using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Abstractions;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>GET /api/admin/merchants?unlinked&amp;search&amp;page&amp;pageSize: merchant accounts for the owner link.</summary>
/// <param name="Unlinked">True: only merchants not linked to any store yet.</param>
public sealed record ListMerchantsQuery(bool Unlinked, string? Search, int Page = 1, int PageSize = PageRequest.DefaultPageSize)
    : IQuery<PagedList<MerchantListItem>>;

/// <param name="CanBeLinked">Not linked yet, and passes the account checks of POST /api/admin/stores/{id}/owner.</param>
public sealed record MerchantListItem(
    Guid UserId,
    string DisplayName,
    string? Email,
    string? Phone,
    string AccountStatus,
    bool EmailConfirmed,
    bool CanBeLinked,
    Guid? StoreId,
    string? StoreNumber,
    string? StoreStatus,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Merchants come from Identity (IMerchantSearch); the links from Stores. For "unlinked" the linked owners are
/// passed as an exclusion list, so the search pages and counts stay exact.
/// </summary>
internal sealed class ListMerchantsHandler(IMerchantSearch merchants, IStoreQueries queries)
    : IQueryHandler<ListMerchantsQuery, PagedList<MerchantListItem>>
{
    public async Task<Result<PagedList<MerchantListItem>>> HandleAsync(ListMerchantsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var links = (await queries.OwnerLinksAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(l => l.UserId);
        var page = await merchants.SearchAsync(
            query.Search,
            query.Unlinked ? links.Keys.ToList() : [],
            new PageRequest(query.Page, query.PageSize),
            cancellationToken).ConfigureAwait(false);

        return page.Map(m =>
        {
            var link = links.GetValueOrDefault(m.UserId);
            return new MerchantListItem(
                m.UserId,
                m.DisplayName,
                m.Email,
                m.Phone,
                m.State.ToString(),
                m.EmailConfirmed,
                link is null && m.PassesLinkChecks,
                link?.StoreId,
                link?.StoreNumber,
                link?.Status.ToString(),
                m.CreatedAtUtc);
        });
    }
}

/// <summary>
/// <see cref="IOwnedStoreActions"/> for Identity's user management. The suspension runs the very same
/// <see cref="SuspendStoreAndOwnerCommand"/> handler as POST /api/admin/stores/{id}/suspend-with-owner.
/// </summary>
public sealed class OwnedStoreActions(IStoreRepository stores, ICommandHandler<SuspendStoreAndOwnerCommand> suspendWithOwner)
    : IOwnedStoreActions
{
    public async Task<OwnedStore?> FindByOwnerAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var store = await stores.GetByOwnerAsync(userId, cancellationToken).ConfigureAwait(false);
        return store is null ? null : new OwnedStore(store.Id.Value, store.Number.Value, store.Status.ToString());
    }

    public Task<Result> SuspendStoreAndOwnerAsync(Guid storeId, string reason, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(suspendWithOwner);
        return suspendWithOwner.HandleAsync(new SuspendStoreAndOwnerCommand(storeId, reason, actorId), cancellationToken);
    }
}
