using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Staff;

public static class StaffErrors
{
    public static readonly Error NotFound = new(IdentityErrorCodes.Staff.NotFound);

    public static readonly Error CannotTerminateSelf = new(IdentityErrorCodes.Staff.CannotTerminateSelf);

    public static readonly Error LastAdmin = new(IdentityErrorCodes.Staff.LastAdmin);

    public static Error UnknownPermission(string permission) =>
        new(IdentityErrorCodes.Staff.UnknownPermission, ("permission", permission));
}
