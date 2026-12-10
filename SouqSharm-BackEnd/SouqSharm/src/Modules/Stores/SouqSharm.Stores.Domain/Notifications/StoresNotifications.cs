namespace SouqSharm.Stores.Domain.Notifications;

/// <summary>
/// Stores notification template keys. Every key here must exist in <c>Notifications/Stores.notifications.json</c>
/// (texts in every language, checked at startup by the notification engine and by the architecture tests).
/// </summary>
public static class StoresNotifications
{
    /// <summary>Parameters: {number}.</summary>
    public const string ProfileApproved = "STR.Profile.Approved";

    /// <summary>Parameters: {number}, {reason}.</summary>
    public const string ProfileRejected = "STR.Profile.Rejected";

    /// <summary>Parameters: {number}, {role} (logo, cover or gallery).</summary>
    public const string MediaApproved = "STR.Media.Approved";

    /// <summary>Parameters: {number}, {role}, {reason}.</summary>
    public const string MediaRejected = "STR.Media.Rejected";

    /// <summary>Parameters: {number}. To the merchant just linked as owner (link or transfer).</summary>
    public const string OwnerLinked = "STR.Store.OwnerLinked";

    /// <summary>Parameters: {number}. To the previous owner after a transfer to another merchant has committed.</summary>
    public const string OwnerRemoved = "STR.Store.OwnerRemoved";

    /// <summary>Parameters: {number}, {reason}. Also when the owner's account is suspended with the store.</summary>
    public const string StoreSuspended = "STR.Store.Suspended";

    /// <summary>Parameters: {number}.</summary>
    public const string StoreRestored = "STR.Store.Restored";
}
