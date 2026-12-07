using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Users;

public static class UserErrors
{
    public static readonly Error InvalidCredentials = new(IdentityErrorCodes.User.InvalidCredentials);
    public static readonly Error Suspended = new(IdentityErrorCodes.User.Suspended);
    public static readonly Error Closed = new(IdentityErrorCodes.User.Closed);
    public static readonly Error EmailTaken = new(IdentityErrorCodes.User.EmailTaken);
    public static readonly Error PhoneTaken = new(IdentityErrorCodes.User.PhoneTaken);
    public static readonly Error NotFound = new(IdentityErrorCodes.User.NotFound);
    public static readonly Error TypeInvalid = new(IdentityErrorCodes.User.TypeInvalid);
    public static readonly Error StatusInvalid = new(IdentityErrorCodes.User.StatusInvalid);
    public static readonly Error ContactRequired = new Error(IdentityErrorCodes.Registration.ContactRequired).ForField("email");

    public static Error LockedOut(DateTimeOffset untilUtc) =>
        new(IdentityErrorCodes.User.LockedOut,
            ("until", untilUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)));

    public static Error ReasonRequired(int max) =>
        new(IdentityErrorCodes.User.ReasonRequired, ("max", max.ToString(CultureInfo.InvariantCulture)));

    public static Error OwnsStore(string storeNumber) => new(IdentityErrorCodes.User.OwnsStore, ("storeNumber", storeNumber));

    public static Error HasOpenRequests(int orders, int bookings) =>
        new(IdentityErrorCodes.User.HasOpenRequests,
            ("orders", orders.ToString(CultureInfo.InvariantCulture)),
            ("bookings", bookings.ToString(CultureInfo.InvariantCulture)));

    public static Error InvalidTransition(UserStatus from, UserStatus to) =>
        new(IdentityErrorCodes.User.InvalidTransition, ("from", from.ToString()), ("to", to.ToString()));
}
