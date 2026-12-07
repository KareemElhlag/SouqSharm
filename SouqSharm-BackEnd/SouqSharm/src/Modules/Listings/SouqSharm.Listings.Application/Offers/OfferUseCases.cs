using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Catalog;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Notifications;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Offers;

/// <summary>POST /api/merchant/products/{id}/offers. <paramref name="Kind"/>: "percent" or "fixed".</summary>
public sealed record CreateOfferCommand(Guid MerchantId, Guid ProductId, string Kind, decimal Value, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc) : ICommand<Guid>;

/// <summary>PUT /api/merchant/offers/{id}: new terms, back to Pending.</summary>
public sealed record ChangeOfferCommand(Guid MerchantId, Guid OfferId, string Kind, decimal Value, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc) : ICommand;

/// <summary>DELETE /api/merchant/offers/{id}.</summary>
public sealed record CancelOfferCommand(Guid MerchantId, Guid OfferId) : ICommand;

public sealed record ApproveOfferCommand(Guid OfferId, uint ExpectedVersion, Guid ActorId) : ICommand;

public sealed record RejectOfferCommand(Guid OfferId, uint ExpectedVersion, string Reason, Guid ActorId) : ICommand;

/// <summary>GET /api/offers: products with a running offer. Stores that cannot sell are filtered out.</summary>
public sealed record ListActiveOffersQuery(Guid? CategoryId, int Page = 1, int PageSize = 20) : IQuery<PagedList<ActiveOfferItem>>;

internal static class OfferInput
{
    public static Result<OfferKind> Kind(string? kind) => kind?.Trim().ToUpperInvariant() switch
    {
        "PERCENT" => OfferKind.Percent,
        "FIXED" => OfferKind.Fixed,
        _ => ListingErrors.OfferValueInvalid.ForField("kind"),
    };

    /// <summary>No two open offers of one product may overlap (Q15).</summary>
    public static async Task<Result> CheckOverlapAsync(
        IProductOfferRepository offers,
        ProductId productId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        ProductOfferId? except,
        CancellationToken cancellationToken)
    {
        var open = await offers.ListOpenForProductAsync(productId, cancellationToken).ConfigureAwait(false);
        return open.Any(o => o.Id != except && o.Overlaps(startsAt, endsAt)) ? ListingErrors.OfferOverlaps : Result.Success();
    }
}

internal sealed class CreateOfferHandler(
    IStoreDirectory stores,
    IProductRepository products,
    IProductOfferRepository offers,
    IListingsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<CreateOfferCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateOfferCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, command.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var kind = OfferInput.Kind(command.Kind);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        var product = scope.Value.Product;
        var created = ProductOffer.Create(product, kind.Value, command.Value, command.StartsAtUtc, command.EndsAtUtc, command.MerchantId, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        // Two offers created at the same moment for one product: the product row lock serializes the overlap check.
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                await unitOfWork.LockForUpdateAsync(product, cancellationToken: ct).ConfigureAwait(false);
                var free = await OfferInput.CheckOverlapAsync(offers, product.Id, command.StartsAtUtc, command.EndsAtUtc, null, ct).ConfigureAwait(false);
                if (free.IsFailure)
                {
                    return Result.Failure<Guid>(free.Error);
                }

                offers.Add(created.Value);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success(created.Value.Id.Value);
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ChangeOfferHandler(
    IStoreDirectory stores,
    IProductRepository products,
    IProductOfferRepository offers,
    IListingsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<ChangeOfferCommand>
{
    public async Task<Result> HandleAsync(ChangeOfferCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var offer = await offers.GetByIdAsync(new ProductOfferId(command.OfferId), cancellationToken).ConfigureAwait(false);
        if (offer is null)
        {
            return ListingErrors.OfferNotFound;
        }

        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, offer.ProductId.Value, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return ListingErrors.OfferNotFound;
        }

        var kind = OfferInput.Kind(command.Kind);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        var free = await OfferInput.CheckOverlapAsync(offers, offer.ProductId, command.StartsAtUtc, command.EndsAtUtc, offer.Id, cancellationToken).ConfigureAwait(false);
        if (free.IsFailure)
        {
            return free;
        }

        var changed = offer.Change(scope.Value.Product.Price, kind.Value, command.Value, command.StartsAtUtc, command.EndsAtUtc, clock.UtcNow);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class CancelOfferHandler(
    IStoreDirectory stores,
    IProductOfferRepository offers,
    IListingsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<CancelOfferCommand>
{
    public async Task<Result> HandleAsync(CancelOfferCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await MerchantScope.StoreAsync(stores, command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return store.Error;
        }

        var offer = await offers.GetByIdAsync(new ProductOfferId(command.OfferId), cancellationToken).ConfigureAwait(false);
        if (offer is null || offer.StoreId != store.Value.StoreId)
        {
            return ListingErrors.OfferNotFound;
        }

        var cancelled = offer.Cancel(clock.UtcNow);
        if (cancelled.IsFailure)
        {
            return cancelled;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ApproveOfferHandler(
    IProductOfferRepository offers,
    IListingsUnitOfWork unitOfWork,
    IClock clock,
    IProductRepository products,
    IStoreDirectory stores,
    INotificationService notifications) : ICommandHandler<ApproveOfferCommand>
{
    public async Task<Result> HandleAsync(ApproveOfferCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // One transaction: the decision and its notice to the store owner commit together.
        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var offer = await offers.GetByIdAsync(new ProductOfferId(command.OfferId), ct).ConfigureAwait(false);
                if (offer is null)
                {
                    return ListingErrors.OfferNotFound;
                }

                if (offer.Version != command.ExpectedVersion)
                {
                    return ListingErrors.OfferStaleVersion;
                }

                var approved = offer.Approve(command.ActorId, clock.UtcNow);
                if (approved.IsFailure)
                {
                    return approved;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await OfferNotices.SendAsync(products, stores, notifications, offer, ListingsNotifications.OfferApproved, null, ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class RejectOfferHandler(
    IProductOfferRepository offers,
    IListingsUnitOfWork unitOfWork,
    IClock clock,
    IProductRepository products,
    IStoreDirectory stores,
    INotificationService notifications) : ICommandHandler<RejectOfferCommand>
{
    public async Task<Result> HandleAsync(RejectOfferCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // One transaction: the decision and its notice to the store owner commit together.
        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var offer = await offers.GetByIdAsync(new ProductOfferId(command.OfferId), ct).ConfigureAwait(false);
                if (offer is null)
                {
                    return ListingErrors.OfferNotFound;
                }

                if (offer.Version != command.ExpectedVersion)
                {
                    return ListingErrors.OfferStaleVersion;
                }

                var rejected = offer.Reject(command.ActorId, command.Reason, clock.UtcNow);
                if (rejected.IsFailure)
                {
                    return rejected;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await OfferNotices.SendAsync(
                    products, stores, notifications, offer, ListingsNotifications.OfferRejected, command.Reason?.Trim() ?? string.Empty, ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>The offer decision to the store owner, named after its product (inside the decision's transaction).</summary>
internal static class OfferNotices
{
    public static async Task SendAsync(
        IProductRepository products,
        IStoreDirectory stores,
        INotificationService notifications,
        ProductOffer offer,
        string templateKey,
        string? reason,
        CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(offer.ProductId, cancellationToken).ConfigureAwait(false);
        var parameters = new Dictionary<string, string> { ["name"] = product is null ? string.Empty : ListingNotices.NameOf(product) };
        if (reason is not null)
        {
            parameters["reason"] = reason;
        }

        await ListingNotices.ToStoreOwnerAsync(notifications, stores, offer.StoreId, templateKey, parameters, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListActiveOffersHandler(IOfferQueries queries, IStoreSellingIndex selling, IStoredObjects files, IClock clock)
    : IQueryHandler<ListActiveOffersQuery, PagedList<ActiveOfferItem>>
{
    public async Task<Result<PagedList<ActiveOfferItem>>> HandleAsync(ListActiveOffersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // Store status lives in Stores: stores that cannot sell are left out inside the query (full pages, exact count).
        var excluded = await selling.ListStoresThatCannotSellAsync(cancellationToken).ConfigureAwait(false);
        var page = await queries.ListActiveAsync(clock.UtcNow, query.CategoryId, excluded, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);

        var urls = files.ReadUrls(page.Items.Where(i => i.ImageKey is not null).Select(i => i.ImageKey!).ToList());
        return page.Map(i => i with { ImageUrl = i.ImageKey is null ? null : urls.GetValueOrDefault(i.ImageKey) });
    }
}

/// <summary>Running offers for the catalog quotes.</summary>
public sealed class OfferPricing(IProductOfferRepository offers) : IProductPricing
{
    public async Task<IReadOnlyDictionary<ProductId, Money>> DiscountsAsync(IReadOnlyList<Product> products, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(products);
        if (products.Count == 0)
        {
            return new Dictionary<ProductId, Money>();
        }

        var active = await offers.ListActiveAsync(products.Select(p => p.Id).ToList(), now, cancellationToken).ConfigureAwait(false);
        var result = new Dictionary<ProductId, Money>();
        foreach (var product in products)
        {
            var best = active.Where(o => o.ProductId == product.Id && o.IsActiveAt(now))
                .Select(o => o.DiscountOn(product.Price))
                .OrderByDescending(m => m.Amount)
                .FirstOrDefault();
            if (best is { Amount: > 0 })
            {
                result[product.Id] = best;
            }
        }

        return result;
    }
}
