using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Application.Verification;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Passwords;

/// <summary>
/// Always succeeds with the same answer, whether the account exists or not, is active or not, or is in a cooldown —
/// the page only ever says "if an account exists, a code was sent". The user may type the email or the phone;
/// the code always goes to the email stored on the account (phone verification/SMS is postponed).
/// </summary>
internal sealed class ForgotPasswordHandler(AccountLookup accounts, OtpService otp) : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (user, _) = await accounts.FindAsync(command.Identifier, cancellationToken).ConfigureAwait(false);
        if (user is not null && user.Status == UserStatus.Active)
        {
            // Cooldown / hourly cap results are deliberately not shown (they would reveal that the account exists).
            await otp.SendAsync(user, OtpPurpose.PasswordReset, OtpChannel.Email, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }
}

/// <summary>
/// Code + new password. Success: new password, all sessions end (new security stamp), lockout cleared, the email
/// (where the code went) counts as verified, and a "password changed" email is sent.
/// </summary>
internal sealed class ResetPasswordHandler(
    AccountLookup accounts,
    OtpService otp,
    IPasswordHasher passwordHasher,
    ISessionRepository sessions,
    ISessionValidator sessionValidator,
    IIdentityUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (user, _) = await accounts.FindAsync(command.Identifier, cancellationToken).ConfigureAwait(false);

        // Password rules first (a weak password must not burn the code); unknown account → same answer as a wrong code.
        var policy = PasswordPolicy.Validate(command.NewPassword, user?.Email?.Value ?? command.Identifier, user?.PhoneNumber?.Value);
        if (policy.IsFailure)
        {
            return policy.Error.ForField("newPassword");
        }

        if (user is null || user.Status != UserStatus.Active)
        {
            return OtpErrors.Invalid.ForField("code");
        }

        // PBKDF2 before the transaction. Then ONE transaction (M3): the code check (advisory lock per account, joins this
        // transaction), the new password and the session ends commit together, so a failure can no longer burn the code
        // and leave the old password. A wrong code is still saved and committed (RollbackOnFailure = false): nothing else
        // is written before the code is checked.
        var newHash = passwordHasher.Hash(command.NewPassword);
        var now = clock.UtcNow;
        var ended = new List<SessionId>();
        var attempt = 0;
        var result = await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                ended.Clear();
                if (attempt++ > 0)
                {
                    await unitOfWork.ReloadAsync(user, ct).ConfigureAwait(false);
                }

                var verified = await otp.VerifyAsync(user, OtpPurpose.PasswordReset, command.Code, ct).ConfigureAwait(false);
                if (verified.IsFailure)
                {
                    return Result.Failure(verified.Error.ForField("code"));
                }

                user.ResetPassword(newHash, now);
                user.ConfirmEmail();
                foreach (var session in await sessions.ListActiveAsync(user.Id, now, ct).ConfigureAwait(false))
                {
                    session.Revoke(SessionRevokeReason.SecurityStampChanged, now);
                    ended.Add(session.Id);
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RollbackOnFailure = false },
            cancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
        {
            return result;
        }

        ended.ForEach(sessionValidator.Forget);
        await audit.RecordAsync(
            AuditActions.PasswordReset, "User", user.Id.Value.ToString(),
            new Dictionary<string, string?> { ["sessionsEnded"] = ended.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            actorUserId: user.Id.Value, cancellationToken: cancellationToken).ConfigureAwait(false);
        await otp.NotifyPasswordChangedAsync(user, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

/// <summary>
/// Signed-in change. Wrong current password counts towards the lockout (a stolen session cannot brute-force it).
/// This device stays signed in; every other session ends.
/// </summary>
internal sealed class ChangePasswordHandler(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ISessionRepository sessions,
    ISessionValidator sessionValidator,
    IIdentityUnitOfWork unitOfWork,
    OtpService otp,
    IAuditLog audit,
    IClock clock) : ICommandHandler<ChangePasswordCommand>
{
    public async Task<Result> HandleAsync(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = clock.UtcNow;
        var user = await users.GetByIdAsync(new UserId(command.UserId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return UserErrors.InvalidCredentials;
        }

        if (user.IsLockedOut(now))
        {
            return UserErrors.LockedOut(user.LockoutEndUtc!.Value);
        }

        // PBKDF2 before any lock. A wrong current password counts towards the lockout exactly like a wrong login (C2).
        var checkedHash = user.PasswordHash;
        if (passwordHasher.Verify(checkedHash, command.CurrentPassword) == PasswordCheck.Failed)
        {
            var recorded = await FailedLogins.RecordAsync(user, unitOfWork, now, cancellationToken).ConfigureAwait(false);
            if (recorded.IsFailure)
            {
                return recorded.Error;
            }

            return recorded.Value == FailedLogins.Outcome.Counted
                ? new Error(IdentityErrorCodes.Password.CurrentIncorrect).ForField("currentPassword")
                : UserErrors.LockedOut(user.LockoutEndUtc!.Value);
        }

        if (string.Equals(command.CurrentPassword, command.NewPassword, StringComparison.Ordinal))
        {
            return new Error(IdentityErrorCodes.Password.SameAsCurrent).ForField("newPassword");
        }

        var policy = PasswordPolicy.Validate(command.NewPassword, user.Email?.Value, user.PhoneNumber?.Value);
        if (policy.IsFailure)
        {
            return policy.Error.ForField("newPassword");
        }

        var newHash = passwordHasher.Hash(command.NewPassword);
        var ended = new List<SessionId>();
        var attempt = 0;

        // Optimistic (row version): a parallel change, reset or lockout makes this save conflict; the retry re-reads the
        // account and decides again on the current values.
        var result = await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                ended.Clear();
                if (attempt++ > 0)
                {
                    await unitOfWork.ReloadAsync(user, ct).ConfigureAwait(false);
                    if (!string.Equals(user.PasswordHash, checkedHash, StringComparison.Ordinal))
                    {
                        return Result.Failure(new Error(IdentityErrorCodes.Password.CurrentIncorrect).ForField("currentPassword"));
                    }

                    if (user.IsLockedOut(now))
                    {
                        return Result.Failure(UserErrors.LockedOut(user.LockoutEndUtc!.Value));
                    }
                }

                user.ChangePassword(newHash, now);
                foreach (var session in await sessions.ListActiveAsync(user.Id, now, ct).ConfigureAwait(false))
                {
                    if (session.Id.Value == command.SessionId)
                    {
                        session.AdoptSecurityStamp(user);
                    }
                    else
                    {
                        session.Revoke(SessionRevokeReason.SecurityStampChanged, now);
                        ended.Add(session.Id);
                    }
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
        {
            return result;
        }

        ended.ForEach(sessionValidator.Forget);
        await audit.RecordAsync(
            AuditActions.PasswordChanged, "User", user.Id.Value.ToString(),
            new Dictionary<string, string?> { ["otherSessionsEnded"] = ended.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            actorUserId: user.Id.Value, cancellationToken: cancellationToken).ConfigureAwait(false);

        await otp.NotifyPasswordChangedAsync(user, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
