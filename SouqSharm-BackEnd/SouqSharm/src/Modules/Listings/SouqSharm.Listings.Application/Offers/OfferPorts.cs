using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Application.Offers;

public interface IProductOfferRepository : IRepository<ProductOffer, ProductOfferId>
{
    /// <summary>Every offer of one product that is not cancelled (to check overlaps).</summary>
    Task<IReadOnlyList<ProductOffer>> ListOpenForProductAsync(ProductId productId, CancellationToken cancellationToken = default);

    /// <summary>Approved, not cancelled offers whose period contains <paramref name="now"/>.</summary>
    Task<IReadOnlyList<ProductOffer>> ListActiveAsync(IReadOnlyCollection<ProductId> productIds, DateTimeOffset now, CancellationToken cancellationToken = default);
}

/// <summary>The offers section: a query over active offers on visible products, never a stored list (decision 11).</summary>
public interface IOfferQueries
{
    Task<PagedList<ActiveOfferItem>> ListActiveAsync(DateTimeOffset now, Guid? categoryId, IReadOnlyCollection<Guid> excludedStoreIds, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>The merchant's offers, newest first (cancelled ones included).</summary>
    Task<PagedList<OfferListItem>> ListForStoreAsync(Guid storeId, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>
    /// The team's list of every offer: <paramref name="state"/> is an approval state or "Cancelled" (null = all), optional
    /// store and product; newest submission first with the id as tie-breaker.
    /// </summary>
    Task<PagedList<OfferListItem>> ListAllAsync(string? state, Guid? storeId, Guid? productId, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>The team's queue: offers waiting for approval, oldest first.</summary>
    Task<PagedList<OfferListItem>> ListPendingAsync(PageRequest page, CancellationToken cancellationToken = default);
}

/// <summary>One product in the offers section, prices in the store currency.</summary>
public sealed record ActiveOfferItem(
    Guid OfferId,
    Guid ProductId,
    Guid StoreId,
    IReadOnlyDictionary<string, string> Name,
    string? ImageKey,
    decimal FullPrice,
    decimal Discount,
    decimal Price,
    string Currency,
    string Kind,
    decimal Value,
    DateTimeOffset EndsAtUtc,
    string? ImageUrl = null);

public sealed record OfferListItem(
    Guid Id,
    Guid ProductId,
    Guid StoreId,
    string Kind,
    decimal Value,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string ApprovalState,
    string? RejectionReason,
    bool IsCancelled,
    uint Version);
