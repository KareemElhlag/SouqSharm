namespace SouqSharm.Bookables.Domain.Notifications;

/// <summary>
/// Bookables notification template keys. Every key here must exist in <c>Notifications/Bookables.notifications.json</c>
/// (texts in every language, checked at startup by the notification engine and by the architecture tests).
/// </summary>
public static class BookablesNotifications
{
    /// <summary>Parameters: {number}, {name} (to the store owner).</summary>
    public const string BookingRequested = "BKB.Booking.Requested";

    /// <summary>Parameters: {number}, {status} (to the customer).</summary>
    public const string BookingStatusChanged = "BKB.Booking.StatusChanged";

    /// <summary>Parameters: {number} (to the customer, when the request is put on hold).</summary>
    public const string BookingHeld = "BKB.Booking.Held";

    /// <summary>Parameters: {number}, {status} (to the customer, when the hold ends).</summary>
    public const string BookingResumed = "BKB.Booking.Resumed";
}
