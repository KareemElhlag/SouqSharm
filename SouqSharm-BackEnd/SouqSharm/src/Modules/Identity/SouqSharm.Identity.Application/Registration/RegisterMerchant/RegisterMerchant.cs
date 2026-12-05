using FluentValidation;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Registration.RegisterMerchant;

/// <summary>
/// Body of POST /api/identity/register/merchant. Email or phone, at least one (the other may be left out). Same checks
/// as an individual otherwise (password policy, terms, captcha; the email code when there is an email). The account can
/// do nothing on /api/merchant until the team links it to a store.
/// </summary>
public sealed record RegisterMerchantCommand(
    string? Email,
    string? Phone,
    string Password,
    string FirstName,
    string LastName,
    string PreferredLanguage,
    bool AcceptTerms,
    string TermsVersion,
    string? CaptchaToken = null) : ICommand<RegisterMerchantResponse>
{
    internal RegistrationInput ToInput() =>
        new(Email, Phone, Password, PreferredLanguage, AcceptTerms, TermsVersion, CaptchaToken, ContactOptional: true);

    /// <summary>Never print the password.</summary>
    public override string ToString() => $"{nameof(RegisterMerchantCommand)} {{ Email = {Email} }}";
}

public sealed record RegisterMerchantResponse(Guid UserId, bool IsVerified);

public sealed class RegisterMerchantValidator : AbstractValidator<RegisterMerchantCommand>
{
    public RegisterMerchantValidator()
    {
        RuleFor(x => x.Email).MaximumLength(Email.MaxLength);
        RuleFor(x => x.Phone).MaximumLength(32);
        RuleFor(x => x.Email)
            .Must((command, _) => !string.IsNullOrWhiteSpace(command.Email) || !string.IsNullOrWhiteSpace(command.Phone))
            .WithErrorCode(IdentityErrorCodes.Registration.ContactRequired);
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(PersonName.MaxLength);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(PersonName.MaxLength);
        RuleFor(x => x.PreferredLanguage).NotEmpty().MaximumLength(10);
        RuleFor(x => x.AcceptTerms).Equal(true).WithErrorCode(IdentityErrorCodes.Terms.NotAccepted);
        RuleFor(x => x.TermsVersion).NotEmpty().MaximumLength(20);
        RuleFor(x => x.CaptchaToken).MaximumLength(4096);
    }
}

internal sealed class RegisterMerchantHandler(
    AccountRegistrar registrar,
    IMerchantRepository merchants,
    IClock clock) : ICommandHandler<RegisterMerchantCommand, RegisterMerchantResponse>
{
    public async Task<Result<RegisterMerchantResponse>> HandleAsync(RegisterMerchantCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var name = PersonName.Create(command.FirstName, command.LastName);
        Error[] nameErrors = name.IsFailure ? [name.Error.ForField("firstName")] : [];

        var credentials = await registrar.PrepareAsync(command.ToInput(), nameErrors, cancellationToken).ConfigureAwait(false);
        if (credentials.IsFailure)
        {
            return Result.Failure<RegisterMerchantResponse>(credentials.Error);
        }

        var created = await registrar.CreateAsync(
            credentials.Value,
            _ =>
            {
                var merchant = Merchant.Register(
                    credentials.Value.Email,
                    credentials.Value.Phone,
                    credentials.Value.PasswordHash,
                    name.Value,
                    credentials.Value.Language,
                    clock.UtcNow);
                if (merchant.IsSuccess)
                {
                    merchants.Add(merchant.Value);
                }

                return Task.FromResult(merchant);
            },
            cancellationToken).ConfigureAwait(false);

        return created.Map(merchant => new RegisterMerchantResponse(merchant.Id.Value, merchant.IsVerified));
    }
}
