namespace SouqSharm.Commerce.Domain.Notifications;

/// <summary>
/// Commerce notification template keys. Every key here must exist in <c>Notifications/Commerce.notifications.json</c>
/// (texts in every language, checked at startup by the notification engine and by the architecture tests).
/// </summary>
public static class CommerceNotifications
{
    /// <summary>Parameters: {number} (to the store owner).</summary>
    public const string OrderRequested = "COM.Order.Requested";

    /// <summary>Parameters: {number}, {status} (to the customer).</summary>
    public const string OrderStatusChanged = "COM.Order.StatusChanged";

    /// <summary>Parameters: {number} (to the customer, when the request is put on hold).</summary>
    public const string OrderHeld = "COM.Order.Held";

    /// <summary>Parameters: {number}, {status} (to the customer, when the hold ends).</summary>
    public const string OrderResumed = "COM.Order.Resumed";
}
