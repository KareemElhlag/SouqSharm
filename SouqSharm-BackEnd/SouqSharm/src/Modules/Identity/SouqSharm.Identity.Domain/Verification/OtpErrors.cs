using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Verification;

public static class OtpErrors
{
    public static readonly Error Invalid = new(IdentityErrorCodes.Otp.Invalid);
    public static readonly Error TooManyAttempts = new(IdentityErrorCodes.Otp.TooManyAttempts);
    public static readonly Error LimitReached = new(IdentityErrorCodes.Otp.LimitReached);
    public static readonly Error AlreadyVerified = new(IdentityErrorCodes.Otp.AlreadyVerified);
    public static readonly Error NoDestination = new(IdentityErrorCodes.Otp.NoDestination);

    public static Error TooSoon(int seconds) =>
        new(IdentityErrorCodes.Otp.TooSoon, ("seconds", seconds.ToString(CultureInfo.InvariantCulture)));
}
