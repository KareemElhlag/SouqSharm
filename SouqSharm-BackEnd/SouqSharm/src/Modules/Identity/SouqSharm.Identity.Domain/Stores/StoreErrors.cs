using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Stores;

public static class StoreErrors
{
    public static readonly Error NotEditable = new(IdentityErrorCodes.Store.NotEditable);
    public static readonly Error NotActive = new(IdentityErrorCodes.Store.NotActive);
    public static readonly Error NoCompletedActivity = new(IdentityErrorCodes.Store.NoCompletedActivity);
    public static readonly Error RejectionReasonRequired = new(IdentityErrorCodes.Store.RejectionReasonRequired);
    public static readonly Error NameReserved = new(IdentityErrorCodes.Store.NameReserved);

    public static Error OwnerNameInvalid(int max) =>
        new(IdentityErrorCodes.Store.OwnerNameInvalid, ("max", max.ToString(CultureInfo.InvariantCulture)));

    public static Error InvalidTransition(StoreVerificationStatus from, StoreVerificationStatus to) =>
        new(IdentityErrorCodes.Store.InvalidTransition, ("from", from.ToString()), ("to", to.ToString()));

    public static Error ActivityAlreadyAdded(ActivityCode activity) =>
        new(IdentityErrorCodes.Store.ActivityAlreadyAdded, ("activity", activity.Value));

    public static Error TooManyActivities(int max) =>
        new(IdentityErrorCodes.Store.TooManyActivities, ("max", max.ToString(CultureInfo.InvariantCulture)));

    public static Error ActivityNotFound(ActivityCode activity) =>
        new(IdentityErrorCodes.Store.ActivityNotFound, ("activity", activity.Value));

    public static Error ActivityProfileIncomplete(ActivityCode activity) =>
        new(IdentityErrorCodes.Store.ActivityProfileIncomplete, ("activity", activity.Value));

    public static Error ActivityInvalidTransition(ActivityCode activity, ActivityStatus from, ActivityStatus to) =>
        new(IdentityErrorCodes.Store.ActivityInvalidTransition,
            ("activity", activity.Value), ("from", from.ToString()), ("to", to.ToString()));
}
