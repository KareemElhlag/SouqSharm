using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Notifications;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.Application.Bookings;

/// <summary>
/// The booking notices as domain-event consumers (ADR-0014): a new request notifies the store owner, a team
/// status change notifies the customer — after commit, through the transactional outbox, with the same
/// templates and parameters as the explicit calls. Hold and release keep their own templates (From/To OnHold).
/// A customer cancelling their own request and a system expiry send no notice, as before (the event's ActorId
/// tells them apart from a team move). The owner is read through Stores Contracts at dispatch time; a store
/// without an owner gets none. Redelivery never repeats a notice.
/// </summary>
internal sealed class BookingRequestedNotificationHandler(
    INotificationService notifications,
    IStoreDirectory stores,
    IBookableRepository bookables,
    IBookingRequestRepository bookings) : DomainEventNotificationHandler<BookingRequested>(notifications)
{
    public override async Task HandleAsync(BookingRequested domainEvent, CancellationToken cancellationToken)
    {
        var store = await stores.GetAsync(domainEvent.StoreId, cancellationToken).ConfigureAwait(false);
        if (store?.OwnerUserId is not { } owner)
        {
            return;
        }

        var booking = await bookings.GetByIdAsync(domainEvent.BookingId, cancellationToken).ConfigureAwait(false);
        var bookable = booking is null
            ? null
            : await bookables.GetByIdAsync(booking.BookableId, cancellationToken).ConfigureAwait(false);
        var name = bookable is not null
            ? bookable.Content.Name.Get(bookable.Content.SourceLanguage)
            : booking?.BookableName.Get(SouqSharm.SharedKernel.Primitives.LanguageCode.English) ?? string.Empty;
        await NotifyOnceAsync(
            domainEvent,
            new NotificationRequest(owner, BookablesNotifications.BookingRequested, new Dictionary<string, string>
            {
                ["number"] = domainEvent.Number,
                ["name"] = name,
            }),
            cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class BookingStatusChangedNotificationHandler(INotificationService notifications)
    : DomainEventNotificationHandler<BookingStatusChanged>(notifications)
{
    public override async Task HandleAsync(BookingStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        var (template, parameters) = domainEvent switch
        {
            { To: BookingStatus.OnHold } => (
                BookablesNotifications.BookingHeld,
                new Dictionary<string, string> { ["number"] = domainEvent.Number }),
            { From: BookingStatus.OnHold } => (
                BookablesNotifications.BookingResumed,
                new Dictionary<string, string> { ["number"] = domainEvent.Number, ["status"] = domainEvent.To.ToString() }),
            // A team move only: the customer's own cancel and the system expiry (no actor) stay silent.
            { ActorId: { } actor } when actor != domainEvent.CustomerId => (
                BookablesNotifications.BookingStatusChanged,
                new Dictionary<string, string> { ["number"] = domainEvent.Number, ["status"] = domainEvent.To.ToString() }),
            _ => (null, null),
        };
        if (template is not null && parameters is not null)
        {
            await NotifyOnceAsync(
                domainEvent,
                new NotificationRequest(domainEvent.CustomerId, template, parameters),
                cancellationToken).ConfigureAwait(false);
        }
    }
}
