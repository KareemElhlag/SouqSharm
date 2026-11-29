using FluentValidation;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Sessions;

namespace SouqSharm.Identity.Application.Auth.Login;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    /// <summary>Generous (passphrases) but bounded: hashing is slow on purpose.</summary>
    public const int MaxPasswordLength = 256;

    public LoginValidator()
    {
        RuleFor(x => x.Identifier).NotEmpty().MaximumLength(254);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(MaxPasswordLength);
        RuleFor(x => x.ClientType)
            .Must(value => LoginCommand.TryParseClientType(value, out _))
            .WithErrorCode(IdentityErrorCodes.Auth.InvalidClientType);
        RuleFor(x => x.DeviceName).MaximumLength(UserSession.MaxDeviceNameLength);
    }
}
