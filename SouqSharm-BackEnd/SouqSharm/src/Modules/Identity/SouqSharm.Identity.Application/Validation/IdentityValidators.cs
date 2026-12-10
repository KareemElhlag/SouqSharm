using FluentValidation;
using SouqSharm.Identity.Application.Accounts;
using SouqSharm.Identity.Application.Me;
using SouqSharm.Identity.Application.Staff;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Application.Validation;

// Request shape only, mirroring what the handlers/domain already refuse, with the same catalog codes.
// Existence, state transitions, password policy and duplicates stay in the handlers.

public sealed class ListUsersQueryValidator : AbstractValidator<ListUsersQuery>
{
    public ListUsersQueryValidator()
    {
        RuleFor(x => x.Type)
            .Must(type => string.IsNullOrWhiteSpace(type)
                || (Enum.TryParse<AccountType>(type, ignoreCase: true, out var parsed)
                    && parsed is AccountType.Individual or AccountType.Merchant))
            .WithErrorCode(IdentityErrorCodes.User.TypeInvalid);
        RuleFor(x => x.Status)
            .Must(status => string.IsNullOrWhiteSpace(status)
                || (Enum.TryParse<UserStatus>(status, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)))
            .WithErrorCode(IdentityErrorCodes.User.StatusInvalid);
    }
}

public sealed class SuspendUserCommandValidator : AbstractValidator<SuspendUserCommand>
{
    public SuspendUserCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(IdentityErrorCodes.User.ReasonRequired).Length(1, User.MaxSuspensionReasonLength).WithErrorCode(IdentityErrorCodes.User.ReasonRequired);
}

public sealed class CloseUserCommandValidator : AbstractValidator<CloseUserCommand>
{
    public CloseUserCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(IdentityErrorCodes.User.ReasonRequired).Length(1, User.MaxSuspensionReasonLength).WithErrorCode(IdentityErrorCodes.User.ReasonRequired);
}

public sealed class TerminateStaffCommandValidator : AbstractValidator<TerminateStaffCommand>
{
    public TerminateStaffCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(IdentityErrorCodes.User.ReasonRequired).Length(1, User.MaxSuspensionReasonLength).WithErrorCode(IdentityErrorCodes.User.ReasonRequired);
}

public sealed class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        RuleFor(x => x.FirstName).NotNull().WithErrorCode(IdentityErrorCodes.Name.Invalid).Length(1, PersonName.MaxLength).WithErrorCode(IdentityErrorCodes.Name.Invalid);
        RuleFor(x => x.LastName).NotNull().WithErrorCode(IdentityErrorCodes.Name.Invalid).Length(1, PersonName.MaxLength).WithErrorCode(IdentityErrorCodes.Name.Invalid);
        RuleFor(x => x.PreferredLanguage)
            .Must(language => LanguageCode.TryParse(language, out var parsed) && languages.IsSupported(parsed))
            .WithErrorCode(IdentityErrorCodes.Registration.LanguageUnsupported);
        RuleFor(x => x.City).MaximumLength(UpdateMyProfileHandler.MaxCityLength).WithErrorCode(IdentityErrorCodes.Profile.CityInvalid);
    }
}

public sealed class CreateStaffCommandValidator : AbstractValidator<CreateStaffCommand>
{
    public CreateStaffCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        RuleFor(x => x.Email).Must(email => Email.Create(email).IsSuccess).WithErrorCode(IdentityErrorCodes.Email.Invalid);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.FirstName).NotNull().WithErrorCode(IdentityErrorCodes.Name.Invalid).Length(1, PersonName.MaxLength).WithErrorCode(IdentityErrorCodes.Name.Invalid);
        RuleFor(x => x.LastName).NotNull().WithErrorCode(IdentityErrorCodes.Name.Invalid).Length(1, PersonName.MaxLength).WithErrorCode(IdentityErrorCodes.Name.Invalid);
        RuleFor(x => x.PreferredLanguage)
            .Must(language => LanguageCode.TryParse(language, out var parsed) && languages.IsSupported(parsed))
            .WithErrorCode(IdentityErrorCodes.Registration.LanguageUnsupported);
        StaffPermissionRules.Known(this, x => x.Permissions);
    }
}

public sealed class SetStaffPermissionsCommandValidator : AbstractValidator<SetStaffPermissionsCommand>
{
    public SetStaffPermissionsCommandValidator() => StaffPermissionRules.Known(this, x => x.Permissions);
}

internal static class StaffPermissionRules
{
    /// <summary>Every named permission must be a known one (null means none, as the handlers read it).</summary>
    public static void Known<TMessage>(AbstractValidator<TMessage> validator, System.Linq.Expressions.Expression<Func<TMessage, IReadOnlyList<string>>> permissions)
    {
        validator.RuleFor(permissions)
            .Must(list => (list ?? []).All(permission => StaffPermissions.IsKnown(permission?.Trim())))
            .WithErrorCode(IdentityErrorCodes.Staff.UnknownPermission)
            .WithState((_, list) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["permission"] = (list ?? []).Select(p => p?.Trim() ?? string.Empty).FirstOrDefault(p => !StaffPermissions.IsKnown(p)) ?? string.Empty,
            });
    }
}
