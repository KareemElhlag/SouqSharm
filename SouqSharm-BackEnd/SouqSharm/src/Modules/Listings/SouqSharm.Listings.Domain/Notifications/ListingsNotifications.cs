namespace SouqSharm.Listings.Domain.Notifications;

/// <summary>
/// Listings notification template keys. Every key here must exist in <c>Notifications/Listings.notifications.json</c>
/// (texts in every language, checked at startup by the notification engine and by the architecture tests).
/// </summary>
public static class ListingsNotifications
{
    /// <summary>Parameters: {name}.</summary>
    public const string ProductApproved = "LST.Product.Approved";

    /// <summary>Parameters: {name}, {reason}.</summary>
    public const string ProductRejected = "LST.Product.Rejected";

    /// <summary>Parameters: {name} (the product).</summary>
    public const string OfferApproved = "LST.Offer.Approved";

    /// <summary>Parameters: {name} (the product), {reason}.</summary>
    public const string OfferRejected = "LST.Offer.Rejected";
}
