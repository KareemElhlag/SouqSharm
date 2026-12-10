using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Notifications;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>Event-driven booking notices (ADR-0014): only a team move tells the customer; redelivery never repeats.</summary>
public sealed class BookingNotificationConsumerTests
{
    private readonly FakeNotifications _notifications = new();

    private static BookingStatusChanged Changed(BookingStatus to, Guid? actor) =>
        new(new BookingRequestId(Guid.CreateVersion7()), "BK-100001", Data.Customer, BookingStatus.Requested, to, Data.Now, actor);

    [Fact]
    public async Task TeamMove_NotifiesTheCustomerOnce_EvenWhenRedelivered()
    {
        var handler = new BookingStatusChangedNotificationHandler(_notifications);
        var domainEvent = Changed(BookingStatus.Confirmed, Data.Staff);

        await handler.HandleAsync(domainEvent, CancellationToken.None);
        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var notice = Assert.Single(_notifications.Sent);
        Assert.Equal(
            (Data.Customer, BookablesNotifications.BookingStatusChanged, "Confirmed"),
            (notice.RecipientUserId, notice.TemplateKey, notice.Parameters["status"]));
    }

    [Fact]
    public async Task CustomerCancel_AndSystemExpiry_NotifyNobody()
    {
        var handler = new BookingStatusChangedNotificationHandler(_notifications);

        await handler.HandleAsync(Changed(BookingStatus.Cancelled, Data.Customer), CancellationToken.None);
        await handler.HandleAsync(Changed(BookingStatus.Cancelled, actor: null), CancellationToken.None);

        Assert.Empty(_notifications.Sent);
    }

    [Fact]
    public async Task TeamCancel_NotifiesTheCustomer()
    {
        var handler = new BookingStatusChangedNotificationHandler(_notifications);

        await handler.HandleAsync(Changed(BookingStatus.Cancelled, Data.Staff), CancellationToken.None);

        var notice = Assert.Single(_notifications.Sent);
        Assert.Equal("Cancelled", notice.Parameters["status"]);
    }
}
