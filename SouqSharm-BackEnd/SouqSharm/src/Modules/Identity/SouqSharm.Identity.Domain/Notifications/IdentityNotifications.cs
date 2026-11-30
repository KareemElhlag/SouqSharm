namespace SouqSharm.Identity.Domain.Notifications;

/// <summary>
/// Identity's notification template keys. Every key here must exist in <c>Notifications/Identity.notifications.json</c>
/// (texts in every language, checked at startup by the notification engine).
/// </summary>
public static class IdentityNotifications
{
    /// <summary>Parameter: {time} (UTC, yyyy-MM-dd HH:mm).</summary>
    public const string PasswordChanged = "ID.Password.Changed";
}
