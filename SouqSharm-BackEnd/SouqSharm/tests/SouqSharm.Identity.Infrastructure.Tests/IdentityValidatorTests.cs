using FluentValidation.Results;
using SouqSharm.Identity.Application.Accounts;
using SouqSharm.Identity.Application.Me;
using SouqSharm.Identity.Application.Staff;
using SouqSharm.Identity.Application.Validation;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.Tests;

public sealed class IdentityValidatorTests
{
    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    [Fact]
    public void ListUsers_RejectsUnknownTypeAndStatus_AcceptsEmptyAndKnown()
    {
        var validator = new ListUsersQueryValidator();
        Assert.Contains(IdentityErrorCodes.User.TypeInvalid, Codes(validator.Validate(new ListUsersQuery("staff", null, null))));
        Assert.Contains(IdentityErrorCodes.User.StatusInvalid, Codes(validator.Validate(new ListUsersQuery(null, "gone", null))));
        Assert.True(validator.Validate(new ListUsersQuery("merchant", "Active", "mona")).IsValid);
        Assert.True(validator.Validate(new ListUsersQuery(null, null, null)).IsValid);
    }

    [Fact]
    public void ReasonCommands_RequireABoundedReason()
    {
        Assert.Contains(IdentityErrorCodes.User.ReasonRequired,
            Codes(new SuspendUserCommandValidator().Validate(new SuspendUserCommand(Guid.NewGuid(), "", Guid.NewGuid()))));
        Assert.Contains(IdentityErrorCodes.User.ReasonRequired,
            Codes(new CloseUserCommandValidator().Validate(new CloseUserCommand(Guid.NewGuid(), new string('x', 1001), Guid.NewGuid()))));
        Assert.Contains(IdentityErrorCodes.User.ReasonRequired,
            Codes(new TerminateStaffCommandValidator().Validate(new TerminateStaffCommand(Guid.NewGuid(), null, Guid.NewGuid()))));
        Assert.True(new SuspendUserCommandValidator().Validate(new SuspendUserCommand(Guid.NewGuid(), "abuse", Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void UpdateMyProfile_ChecksNameLanguageAndCity()
    {
        var validator = new UpdateMyProfileCommandValidator(SupportedLanguages.Default);
        var invalid = validator.Validate(new UpdateMyProfileCommand(Guid.NewGuid(), "", "Hassan", "xx", new string('x', 101)));
        Assert.Contains(IdentityErrorCodes.Name.Invalid, Codes(invalid));
        Assert.Contains(IdentityErrorCodes.Registration.LanguageUnsupported, Codes(invalid));
        Assert.Contains(IdentityErrorCodes.Profile.CityInvalid, Codes(invalid));
        Assert.True(validator.Validate(new UpdateMyProfileCommand(Guid.NewGuid(), "Mona", "Hassan", "ar", "")).IsValid);
    }

    [Fact]
    public void StaffCommands_CheckShapeAndKnownPermissions()
    {
        var create = new CreateStaffCommandValidator(SupportedLanguages.Default);
        var invalid = create.Validate(new CreateStaffCommand("not-an-email", "", "", "", "", "xx", ["root"]));
        Assert.Contains(IdentityErrorCodes.Email.Invalid, Codes(invalid));
        Assert.Contains(IdentityErrorCodes.Name.Invalid, Codes(invalid));
        Assert.Contains(IdentityErrorCodes.Registration.LanguageUnsupported, Codes(invalid));
        Assert.Contains(IdentityErrorCodes.Staff.UnknownPermission, Codes(invalid));
        Assert.True(create.Validate(new CreateStaffCommand(
            "team@souqsharm.test", "+201001234567", "a-long-password", "Mona", "Hassan", "ar", ["users.manage"])).IsValid);

        var set = new SetStaffPermissionsCommandValidator();
        Assert.Contains(IdentityErrorCodes.Staff.UnknownPermission, Codes(set.Validate(new SetStaffPermissionsCommand(Guid.NewGuid(), ["root"]))));
        Assert.True(set.Validate(new SetStaffPermissionsCommand(Guid.NewGuid(), [])).IsValid);
    }
}
