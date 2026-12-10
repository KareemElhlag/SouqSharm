using SouqSharm.Listings.Application.Common;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Offers;

/// <summary>GET api/merchant/offers: my store's offers, newest first.</summary>
public sealed record ListMyOffersQuery(Guid MerchantId, int Page = 1, int PageSize = 20) : IQuery<PagedList<OfferListItem>>;

/// <summary>GET api/admin/offers/pending: offers waiting for the team, oldest first.</summary>
public sealed record ListPendingOffersQuery(int Page = 1, int PageSize = 20) : IQuery<PagedList<OfferListItem>>;

/// <summary>GET api/admin/offers: every offer, any state ("Pending", "Approved", "Rejected", "Cancelled").</summary>
public sealed record ListAllOffersQuery(string? State, Guid? StoreId, Guid? ProductId, int Page = 1, int PageSize = 20) : IQuery<PagedList<OfferListItem>>;

internal sealed class ListAllOffersHandler(IOfferQueries queries) : IQueryHandler<ListAllOffersQuery, PagedList<OfferListItem>>
{
    public async Task<Result<PagedList<OfferListItem>>> HandleAsync(ListAllOffersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!string.IsNullOrWhiteSpace(query.State) && !string.Equals(query.State.Trim(), "Cancelled", StringComparison.OrdinalIgnoreCase)
            && ListFilters.ParseEnum<ApprovalState>(query.State, "state").IsFailure)
        {
            return ListFilters.Invalid("state");
        }

        return await queries.ListAllAsync(query.State?.Trim(), query.StoreId, query.ProductId, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListMyOffersHandler(IStoreDirectory stores, IOfferQueries queries) : IQueryHandler<ListMyOffersQuery, PagedList<OfferListItem>>
{
    public async Task<Result<PagedList<OfferListItem>>> HandleAsync(ListMyOffersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var store = await MerchantScope.StoreAsync(stores, query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return store.Error;
        }

        return await queries.ListForStoreAsync(store.Value.StoreId, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListPendingOffersHandler(IOfferQueries queries) : IQueryHandler<ListPendingOffersQuery, PagedList<OfferListItem>>
{
    public async Task<Result<PagedList<OfferListItem>>> HandleAsync(ListPendingOffersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await queries.ListPendingAsync(new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}
