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
        var policy = PasswordPolicy.Validate(command.NewPassword, user?.Email.Value ?? command.Identifier, user?.PhoneNumber.Value);
        if (policy.IsFailure)
        {
            return policy.Error.ForField("newPassword");
        }

        if (user is null || user.Status != UserStatus.Active)
        {
            return OtpErrors.Invalid.ForField("code");
        }

        var verified = await otp.VerifyAsync(user, OtpPurpose.PasswordReset, command.Code, cancellationToken).ConfigureAwait(false);
        if (verified.IsFailure)
        {
            return verified.Error.ForField("code");
        }

        var now = clock.UtcNow;
        user.ResetPassword(passwordHasher.Hash(command.NewPassword), now);
        user.ConfirmEmail();

        var active = await sessions.ListActiveAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        foreach (var session in active)
        {
            session.Revoke(SessionRevokeReason.SecurityStampChanged, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var session in active)
        {
            sessionValidator.Forget(session.Id);
        }

        await audit.RecordAsync(
            AuditActions.PasswordReset, "User", user.Id.Value.ToString(),
            new Dictionary<string, string?> { ["sessionsEnded"] = active.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) },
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

        if (passwordHasher.Verify(user.PasswordHash, command.CurrentPassword) == PasswordCheck.Failed)
        {
            await FailedLogins.RecordAsync(user, users, unitOfWork, now, cancellationToken).ConfigureAwait(false);
            return user.IsLockedOut(now)
                ? UserErrors.LockedOut(user.LockoutEndUtc!.Value)
                : new Error(IdentityErrorCodes.Password.CurrentIncorrect).ForField("currentPassword");
        }

        if (string.Equals(command.CurrentPassword, command.NewPassword, StringComparison.Ordinal))
        {
            return new Error(IdentityErrorCodes.Password.SameAsCurrent).ForField("newPassword");
        }

        var policy = PasswordPolicy.Validate(command.NewPassword, user.Email.Value, user.PhoneNumber.Value);
        if (policy.IsFailure)
        {
            return policy.Error.ForField("newPassword");
        }

        user.ChangePassword(passwordHasher.Hash(command.NewPassword), now);

        var ended = new List<SessionId>();
        foreach (var session in await sessions.ListActiveAsync(user.Id, now, cancellationToken).ConfigureAwait(false))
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

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        ended.ForEach(sessionValidator.Forget);
        await audit.RecordAsync(
            AuditActions.PasswordChanged, "User", user.Id.Value.ToString(),
            new Dictionary<string, string?> { ["otherSessionsEnded"] = ended.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            actorUserId: user.Id.Value, cancellationToken: cancellationToken).ConfigureAwait(false);

        await otp.NotifyPasswordChangedAsync(user, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
