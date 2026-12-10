using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Notifications;
using SouqSharm.Listings.Domain.Offers;

namespace SouqSharm.Listings.UnitTests;

/// <summary>Event-driven listings notices (ADR-0014), including the offer rejection that used to raise no event.</summary>
public sealed class ListingNotificationConsumerTests
{
    [Fact]
    public async Task OfferRejected_RaisesAnEvent_AndTheConsumerNotifiesTheOwnerOnce()
    {
        var stores = new FakeStores();
        stores.Add(Data.Merchant);
        var products = new FakeProducts();
        var product = Data.Approved();
        products.Add(product);
        var offers = new FakeOffers();
        var offer = ProductOffer.Create(
            product, OfferKind.Percent, 10, Data.Now.AddDays(-1), Data.Now.AddDays(7), Data.Merchant, Data.Now).Value;
        offers.Add(offer);
        var notifications = new FakeNotifications();

        Assert.True(offer.Reject(Data.Staff, "Too deep", Data.Now).IsSuccess);
        var domainEvent = Assert.Single(offer.DomainEvents.OfType<ProductOfferRejected>());
        var handler = new ProductOfferRejectedNotificationHandler(notifications, stores, offers, products);
        await handler.HandleAsync(domainEvent, CancellationToken.None);
        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var notice = Assert.Single(notifications.Sent);
        Assert.Equal(
            (Data.Merchant, ListingsNotifications.OfferRejected, "Too deep"),
            (notice.RecipientUserId, notice.TemplateKey, notice.Parameters["reason"]));
        Assert.False(string.IsNullOrEmpty(notice.Parameters["name"]));
    }
}
