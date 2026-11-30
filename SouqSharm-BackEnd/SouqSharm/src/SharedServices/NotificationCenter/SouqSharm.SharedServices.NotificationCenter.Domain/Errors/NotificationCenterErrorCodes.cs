namespace SouqSharm.SharedServices.NotificationCenter.Domain.Errors;

/// <summary>
/// The only place in code where NotificationCenter error keys are written.
/// Every key here must exist in <c>Errors/NotificationCenter.errors.json</c> (and vice versa).
/// </summary>
public static class NotificationCenterErrorCodes
{
    public static class Notification
    {
        public const string NotFound = "NTF.Notification.NotFound";
    }

    public static class Recipient
    {
        public const string NotFound = "NTF.Recipient.NotFound";
    }
}
