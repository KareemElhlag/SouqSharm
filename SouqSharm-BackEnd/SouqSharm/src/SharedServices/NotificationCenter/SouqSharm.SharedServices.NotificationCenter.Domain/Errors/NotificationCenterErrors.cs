using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedServices.NotificationCenter.Domain.Errors;

public static class NotificationCenterErrors
{
    public static readonly Error NotificationNotFound = new(NotificationCenterErrorCodes.Notification.NotFound);

    public static readonly Error RecipientNotFound = new(NotificationCenterErrorCodes.Recipient.NotFound);
}
