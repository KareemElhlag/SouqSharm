using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Individuals;

public static class IndividualErrors
{
    public static readonly Error InvalidAddress = new(IdentityErrorCodes.Address.Invalid);
    public static readonly Error AddressNotFound = new(IdentityErrorCodes.Address.NotFound);

    public static Error AddressLimitReached(int max) =>
        new(IdentityErrorCodes.Address.LimitReached, ("max", max.ToString(CultureInfo.InvariantCulture)));
}
