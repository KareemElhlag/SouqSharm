using FluentValidation;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Application.Registration.RegisterStore;

/// <summary>Request shape only. Formats, reserved names, activity availability and duplicates are checked in the handler.</summary>
public sealed class RegisterStoreValidator : AbstractValidator<RegisterStoreCommand>
{
    public const int MaxStoreNameLength = 150;

    public RegisterStoreValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(Email.MaxLength);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.StoreName).NotEmpty();
        RuleForEach(x => x.StoreName.Values)
            .MaximumLength(MaxStoreNameLength)
            .OverridePropertyName(nameof(RegisterStoreCommand.StoreName))
            .When(x => x.StoreName is not null);
        RuleFor(x => x.StoreName.Count).LessThanOrEqualTo(3)
            .OverridePropertyName(nameof(RegisterStoreCommand.StoreName))
            .When(x => x.StoreName is not null);
        RuleFor(x => x.OwnerName).NotEmpty().MaximumLength(Store.MaxOwnerNameLength);
        RuleFor(x => x.Activity).NotEmpty().MaximumLength(50);
        RuleFor(x => x.PreferredLanguage).NotEmpty().MaximumLength(10);
        RuleFor(x => x.AcceptTerms).Equal(true).WithErrorCode(IdentityErrorCodes.Terms.NotAccepted);
        RuleFor(x => x.TermsVersion).NotEmpty().MaximumLength(20);
        RuleFor(x => x.CaptchaToken).MaximumLength(4096);
    }
}
