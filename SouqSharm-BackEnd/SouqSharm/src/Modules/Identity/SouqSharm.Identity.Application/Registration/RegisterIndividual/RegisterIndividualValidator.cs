using FluentValidation;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Application.Registration.RegisterIndividual;

/// <summary>Request shape only (required, lengths). Business rules (formats, password policy, duplicates) are in the handler.</summary>
public sealed class RegisterIndividualValidator : AbstractValidator<RegisterIndividualCommand>
{
    public RegisterIndividualValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(Email.MaxLength);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(PersonName.MaxLength);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(PersonName.MaxLength);
        RuleFor(x => x.PreferredLanguage).NotEmpty().MaximumLength(10);
        RuleFor(x => x.AcceptTerms).Equal(true).WithErrorCode(IdentityErrorCodes.Terms.NotAccepted);
        RuleFor(x => x.TermsVersion).NotEmpty().MaximumLength(20);
        RuleFor(x => x.CaptchaToken).MaximumLength(4096);
    }
}
