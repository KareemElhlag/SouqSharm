using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Verification;

/// <summary>
/// Send a code to the signed-in user's own email. Built from the token, never the body.
/// (Phone verification is postponed: the phone is stored account data for now — see docs/build/09.)
/// </summary>
public sealed record SendEmailVerificationCommand(Guid UserId) : ICommand;

/// <summary>Confirm the email with the received code.</summary>
public sealed record ConfirmEmailCommand(Guid UserId, string? Code) : ICommand
{
    public override string ToString() => nameof(ConfirmEmailCommand);
}

internal sealed class SendEmailVerificationHandler(IUserRepository users, OtpService otp)
    : ICommandHandler<SendEmailVerificationCommand>
{
    public async Task<Result> HandleAsync(SendEmailVerificationCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await users.GetByIdAsync(new UserId(command.UserId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return OtpErrors.Invalid;
        }

        if (user.EmailConfirmed)
        {
            return OtpErrors.AlreadyVerified;
        }

        return await otp.SendAsync(user, OtpPurpose.EmailVerification, OtpChannel.Email, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ConfirmEmailHandler(IUserRepository users, IIdentityUnitOfWork unitOfWork, OtpService otp)
    : ICommandHandler<ConfirmEmailCommand>
{
    public async Task<Result> HandleAsync(ConfirmEmailCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await users.GetByIdAsync(new UserId(command.UserId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return OtpErrors.Invalid;
        }

        if (user.EmailConfirmed)
        {
            return OtpErrors.AlreadyVerified;
        }

        // One transaction: the consumed code and the confirmed email commit together (same fix as M3). A wrong code is
        // still committed as a counted guess (RollbackOnFailure = false; nothing else is written before the check).
        var attempt = 0;
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                if (attempt++ > 0)
                {
                    await unitOfWork.ReloadAsync(user, ct).ConfigureAwait(false);
                    if (user.EmailConfirmed)
                    {
                        return OtpErrors.AlreadyVerified;
                    }
                }

                var verified = await otp.VerifyAsync(user, OtpPurpose.EmailVerification, command.Code, ct).ConfigureAwait(false);
                if (verified.IsFailure)
                {
                    return verified.Error.ForField("code");
                }

                user.ConfirmEmail();
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RollbackOnFailure = false },
            cancellationToken).ConfigureAwait(false);
    }
}
