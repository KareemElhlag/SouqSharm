using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Domain.Notifications;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Common;

/// <summary>
/// The listings notices as domain-event consumers (ADR-0014): a team decision on a product or an offer notifies
/// the store owner after commit, through the transactional outbox. Same recipient, template and parameters as
/// the explicit calls; the product name and the owner are read at dispatch time (the owner through Stores
/// Contracts, never its internals), a store without an owner gets none. Redelivery never repeats a notice.
/// </summary>
internal abstract class ListingOwnerNotificationHandler<TEvent>(
    INotificationService notifications,
    IStoreDirectory stores) : DomainEventNotificationHandler<TEvent>(notifications)
    where TEvent : SouqSharm.SharedKernel.Domain.IDomainEvent
{
    protected async Task NotifyStoreOwnerAsync(
        TEvent domainEvent,
        Guid storeId,
        string templateKey,
        Dictionary<string, string> parameters,
        CancellationToken cancellationToken)
    {
        var store = await stores.GetAsync(storeId, cancellationToken).ConfigureAwait(false);
        if (store?.OwnerUserId is { } owner)
        {
            await NotifyOnceAsync(
                domainEvent,
                new NotificationRequest(owner, templateKey, parameters),
                cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The product name in the language the merchant wrote it in; empty when the product is gone.</summary>
    protected static string NameOf(Product? product) =>
        product is null ? string.Empty : product.Content.Name.Get(product.Content.SourceLanguage);
}

internal sealed class ProductApprovedNotificationHandler(
    INotificationService notifications,
    IStoreDirectory stores,
    IProductRepository products) : ListingOwnerNotificationHandler<ProductApproved>(notifications, stores)
{
    public override async Task HandleAsync(ProductApproved domainEvent, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(domainEvent.ProductId, cancellationToken).ConfigureAwait(false);
        if (product is not null)
        {
            await NotifyStoreOwnerAsync(
                domainEvent,
                product.StoreId,
                ListingsNotifications.ProductApproved,
                new Dictionary<string, string> { ["name"] = NameOf(product) },
                cancellationToken).ConfigureAwait(false);
        }
    }
}

internal sealed class ProductRejectedNotificationHandler(
    INotificationService notifications,
    IStoreDirectory stores,
    IProductRepository products) : ListingOwnerNotificationHandler<ProductRejected>(notifications, stores)
{
    public override async Task HandleAsync(ProductRejected domainEvent, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(domainEvent.ProductId, cancellationToken).ConfigureAwait(false);
        if (product is not null)
        {
            await NotifyStoreOwnerAsync(
                domainEvent,
                product.StoreId,
                ListingsNotifications.ProductRejected,
                new Dictionary<string, string> { ["name"] = NameOf(product), ["reason"] = domainEvent.Reason },
                cancellationToken).ConfigureAwait(false);
        }
    }
}

internal sealed class ProductOfferApprovedNotificationHandler(
    INotificationService notifications,
    IStoreDirectory stores,
    IProductOfferRepository offers,
    IProductRepository products) : ListingOwnerNotificationHandler<ProductOfferApproved>(notifications, stores)
{
    public override async Task HandleAsync(ProductOfferApproved domainEvent, CancellationToken cancellationToken)
    {
        var offer = await offers.GetByIdAsync(domainEvent.OfferId, cancellationToken).ConfigureAwait(false);
        if (offer is not null)
        {
            var product = await products.GetByIdAsync(offer.ProductId, cancellationToken).ConfigureAwait(false);
            await NotifyStoreOwnerAsync(
                domainEvent,
                offer.StoreId,
                ListingsNotifications.OfferApproved,
                new Dictionary<string, string> { ["name"] = NameOf(product) },
                cancellationToken).ConfigureAwait(false);
        }
    }
}

internal sealed class ProductOfferRejectedNotificationHandler(
    INotificationService notifications,
    IStoreDirectory stores,
    IProductOfferRepository offers,
    IProductRepository products) : ListingOwnerNotificationHandler<ProductOfferRejected>(notifications, stores)
{
    public override async Task HandleAsync(ProductOfferRejected domainEvent, CancellationToken cancellationToken)
    {
        var offer = await offers.GetByIdAsync(domainEvent.OfferId, cancellationToken).ConfigureAwait(false);
        if (offer is not null)
        {
            var product = await products.GetByIdAsync(offer.ProductId, cancellationToken).ConfigureAwait(false);
            await NotifyStoreOwnerAsync(
                domainEvent,
                offer.StoreId,
                ListingsNotifications.OfferRejected,
                new Dictionary<string, string> { ["name"] = NameOf(product), ["reason"] = domainEvent.Reason },
                cancellationToken).ConfigureAwait(false);
        }
    }
}
