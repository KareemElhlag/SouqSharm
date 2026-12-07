using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Notifications;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Bookables.Application.Bookings;

/// <summary>
/// <see cref="IOpenRequestHolds"/> for booking requests. Saves with SaveChanges only (no own transaction): called
/// inside the Identity or Stores transaction, Bookables joins it, so the account or store change and the holds commit
/// together. The customer gets an in-app notice for the hold and for the release.
/// </summary>
public sealed class BookingHolds(
    IBookingRequestRepository bookings,
    IBookablesUnitOfWork unitOfWork,
    INotificationService notifications,
    IClock clock,
    IEnumerable<IHoldBlocker> blockers) : IOpenRequestHolds
{
    public const string ReleasedNote = "Account restored.";

    public string Kind => "bookings";

    public Task<int> CountOpenAsync(HoldTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (customer, store) = Scope(target);
        return bookings.CountOpenAsync(customer, store, cancellationToken);
    }

    public async Task<int> HoldAsync(HoldTarget target, string reason, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (customer, store) = Scope(target);
        var now = clock.UtcNow;
        var held = new List<BookingRequest>();
        foreach (var booking in await bookings.ListForHoldAsync(customer, store, onHold: false, cancellationToken).ConfigureAwait(false))
        {
            if (booking.Hold(reason, actorId, now).IsSuccess)
            {
                held.Add(booking);
            }
        }

        if (held.Count == 0)
        {
            return 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var booking in held)
        {
            _ = await notifications.NotifyAsync(
                new NotificationRequest(booking.CustomerId, BookablesNotifications.BookingHeld, new Dictionary<string, string> { ["number"] = booking.Number }),
                cancellationToken).ConfigureAwait(false);
        }

        return held.Count;
    }

    public async Task<int> ReleaseAsync(HoldTarget target, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (customer, store) = Scope(target);
        var now = clock.UtcNow;
        var released = new List<BookingRequest>();
        var onHold = await bookings.ListForHoldAsync(customer, store, onHold: true, cancellationToken).ConfigureAwait(false);

        // Held for two reasons: a request whose other party (its store, or its buyer) is still suspended stays on hold
        // with its previous status kept; that party's restore releases it.
        var other = target.OtherParty();
        var blocked = await blockers.BlockedAsync(
            other,
            onHold.Select(r => other == HoldSubject.Store ? r.StoreId : r.CustomerId),
            cancellationToken).ConfigureAwait(false);
        foreach (var booking in onHold)
        {
            if (blocked.Contains(other == HoldSubject.Store ? booking.StoreId : booking.CustomerId))
            {
                continue;
            }

            if (booking.Release(ReleasedNote, actorId, now).IsSuccess)
            {
                released.Add(booking);
            }
        }

        if (released.Count == 0)
        {
            return 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var booking in released)
        {
            _ = await notifications.NotifyAsync(
                new NotificationRequest(booking.CustomerId, BookablesNotifications.BookingResumed, new Dictionary<string, string>
                {
                    ["number"] = booking.Number,
                    ["status"] = booking.Status.ToString(),
                }),
                cancellationToken).ConfigureAwait(false);
        }

        return released.Count;
    }

    private static (Guid? Customer, Guid? Store) Scope(HoldTarget target) =>
        target.Subject == HoldSubject.Customer ? (target.Id, null) : (null, target.Id);
}
