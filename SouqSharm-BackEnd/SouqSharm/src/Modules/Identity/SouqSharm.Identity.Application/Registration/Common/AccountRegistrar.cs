using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Application.Verification;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Registration.Common;

/// <summary>What every registration form sends, whatever the account type.</summary>
public sealed record RegistrationInput(
    string? Email,
    string? Phone,
    string? Password,
    string? PreferredLanguage,
    bool AcceptTerms,
    string? TermsVersion,
    string? CaptchaToken);

/// <summary>Checked, normalised login data, with the password already hashed.</summary>
public sealed record AccountCredentials(Email Email, PhoneNumber Phone, LanguageCode Language, string PasswordHash);

/// <summary>
/// The steps shared by "register individual" and "register store", in the order that closes the known gaps
/// (see docs/build/07-registration.md):
/// bot check → terms → field checks (all errors at once) → hash (always, so a taken email is not faster) →
/// in one transaction: release abandoned registrations, reject live duplicates, create, save →
/// database unique violation (race) mapped to the same EmailTaken/PhoneTaken errors →
/// after commit: the email verification code is sent automatically.
/// </summary>
public sealed class AccountRegistrar(
    IUserRepository users,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IPhoneNumberParser phoneParser,
    ICaptchaVerifier captcha,
    RegistrationSettings settings,
    OtpService otp,
    IClock clock)
{
    public async Task<Result<AccountCredentials>> PrepareAsync(
        RegistrationInput input,
        IEnumerable<Error> otherFieldErrors,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(otherFieldErrors);

        if (!await captcha.VerifyAsync(input.CaptchaToken, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<AccountCredentials>(new Error(IdentityErrorCodes.Registration.CaptchaFailed).ForField("captchaToken"));
        }

        var errors = new List<Error>();

        if (!input.AcceptTerms)
        {
            errors.Add(new Error(IdentityErrorCodes.Terms.NotAccepted).ForField("acceptTerms"));
        }
        else if (!string.Equals(input.TermsVersion?.Trim(), settings.TermsVersion, StringComparison.Ordinal))
        {
            errors.Add(new Error(IdentityErrorCodes.Terms.Outdated, ("version", settings.TermsVersion)).ForField("termsVersion"));
        }

        if (!LanguageCodeExtensions.TryParseIsoCode(input.PreferredLanguage, out var language))
        {
            errors.Add(new Error(IdentityErrorCodes.Registration.LanguageUnsupported).ForField("preferredLanguage"));
        }

        var email = Email.Create(input.Email);
        if (email.IsFailure)
        {
            errors.Add(email.Error.ForField("email"));
        }
        else if (DisposableEmailDomains.IsDisposable(email.Value.Domain))
        {
            errors.Add(new Error(IdentityErrorCodes.Email.Disposable).ForField("email"));
        }

        var phone = phoneParser.Parse(input.Phone);
        if (phone.IsFailure)
        {
            errors.Add(phone.Error.ForField("phone"));
        }

        var password = PasswordPolicy.Validate(
            input.Password,
            email.IsSuccess ? email.Value.Value : input.Email,
            phone.IsSuccess ? phone.Value.Value : null);
        if (password.IsFailure)
        {
            errors.Add(password.Error.ForField("password"));
        }

        errors.AddRange(otherFieldErrors);

        // Hash even when something above failed: every request costs the same time (no timing hints).
        var passwordHash = passwordHasher.Hash(input.Password ?? string.Empty);

        if (errors.Count > 0)
        {
            return Result.Failure<AccountCredentials>(new ValidationError(errors));
        }

        return new AccountCredentials(email.Value, phone.Value, language, passwordHash);
    }

    /// <summary>
    /// Runs <paramref name="createAccount"/> (which builds the aggregate and adds it to its repository) inside one
    /// transaction, after making sure the email and phone are free, and saves.
    /// </summary>
    public async Task<Result<TAccount>> CreateAsync<TAccount>(
        AccountCredentials credentials,
        Func<CancellationToken, Task<Result<TAccount>>> createAccount,
        CancellationToken cancellationToken)
        where TAccount : User
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(createAccount);

        Result<TAccount> created;
        try
        {
            created = await unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    var free = await EnsureFreeAsync(credentials, ct).ConfigureAwait(false);
                    if (free.IsFailure)
                    {
                        return Result.Failure<TAccount>(free.Error);
                    }

                    var account = await createAccount(ct).ConfigureAwait(false);
                    if (account.IsFailure)
                    {
                        return account;
                    }

                    account.Value.AcceptTerms(settings.TermsVersion, clock.UtcNow);
                    await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                    return account;
                },
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == IdentityConstraints.UniqueEmail)
        {
            return Result.Failure<TAccount>(UserErrors.EmailTaken.ForField("email"));
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == IdentityConstraints.UniquePhone)
        {
            return Result.Failure<TAccount>(UserErrors.PhoneTaken.ForField("phone"));
        }

        if (created.IsSuccess)
        {
            // The account is committed: send the email verification code right away (queued, the response does not
            // wait for the email). If this ever fails, the user simply asks for a code from the verification endpoint.
            await otp.SendAsync(created.Value, OtpPurpose.EmailVerification, OtpChannel.Email, cancellationToken).ConfigureAwait(false);
        }

        return created;
    }

    private async Task<Result> EnsureFreeAsync(AccountCredentials credentials, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var ttl = TimeSpan.FromDays(settings.UnverifiedAccountTtlDays);
        var released = false;

        var byEmail = await users.GetByEmailAsync(credentials.Email, cancellationToken).ConfigureAwait(false);
        if (byEmail is not null)
        {
            if (!byEmail.IsAbandonedRegistration(now, ttl))
            {
                return UserErrors.EmailTaken.ForField("email");
            }

            users.Remove(byEmail);
            released = true;
        }

        var byPhone = await users.GetByPhoneAsync(credentials.Phone, cancellationToken).ConfigureAwait(false);
        if (byPhone is not null && !ReferenceEquals(byPhone, byEmail))
        {
            if (!byPhone.IsAbandonedRegistration(now, ttl))
            {
                return UserErrors.PhoneTaken.ForField("phone");
            }

            users.Remove(byPhone);
            released = true;
        }

        if (released)
        {
            // Save the release first so the unique indexes are free before the new row is inserted.
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }
}
