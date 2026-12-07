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
}
