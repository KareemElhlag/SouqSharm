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
}
