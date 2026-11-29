using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

public static class ValueObjectErrors
{
    public static readonly Error InvalidEmail = new(IdentityErrorCodes.Email.Invalid);
    public static readonly Error InvalidPhone = new(IdentityErrorCodes.Phone.Invalid);
    public static readonly Error InvalidStoreNumber = new(IdentityErrorCodes.StoreNumber.Invalid);
    public static readonly Error InvalidActivityCode = new(IdentityErrorCodes.Activity.InvalidCode);
    public static readonly Error InvalidCharacters = new(IdentityErrorCodes.Text.InvalidCharacters);

    public static Error InvalidName(int max) =>
        new(IdentityErrorCodes.Name.Invalid, ("max", max.ToString(CultureInfo.InvariantCulture)));
}
