using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Observability;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Auth.Login;

/// <summary>
/// Password sign-in. Same answer and same time for "no such account" and "wrong password" (no account discovery);
/// a locked account is refused before the password is checked (no brute force during lockout);
/// suspended/closed is only revealed after a correct password.
/// </summary>
internal sealed class LoginHandler(
    AccountLookup accounts,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer,
    IAuditLog audit,
    IClock clock) : ICommandHandler<LoginCommand, AuthResult>
{
    private static string? _timingHash;

    public async Task<Result<AuthResult>> HandleAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!LoginCommand.TryParseClientType(command.ClientType, out var clientType))
        {
            return Result.Failure<AuthResult>(SessionErrors.InvalidClientType.ForField("clientType"));
        }

        var now = clock.UtcNow;
        var (user, _) = await accounts.FindAsync(command.Identifier, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            // Spend the same time as a real check.
            _timingHash ??= passwordHasher.Hash("timing-equaliser-not-a-password");
            passwordHasher.Verify(_timingHash, command.Password);
            await RecordAsync(AuditActions.LoginFailed, null, "unknown_account", command.Identifier, cancellationToken).ConfigureAwait(false);
            return Result.Failure<AuthResult>(UserErrors.InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            await RecordAsync(AuditActions.LoginRefusedLocked, user.Id.Value, "locked_out", command.Identifier, cancellationToken).ConfigureAwait(false);
            return Result.Failure<AuthResult>(UserErrors.LockedOut(user.LockoutEndUtc!.Value));
        }

        // PBKDF2 (slow) runs here, before any lock or transaction.
        var checkedHash = user.PasswordHash;
        var check = passwordHasher.Verify(checkedHash, command.Password);
        if (check == PasswordCheck.Failed)
        {
            // Row lock + re-read inside (C2): every wrong password counts once, the lockout cannot be skipped.
            var recorded = await FailedLogins.RecordAsync(user, unitOfWork, now, cancellationToken).ConfigureAwait(false);
            if (recorded.IsFailure)
            {
                return Result.Failure<AuthResult>(recorded.Error);
            }

            var (action, reason) = recorded.Value switch
            {
                FailedLogins.Outcome.LockedNow => (AuditActions.LoginLockedOut, "wrong_password"),
                FailedLogins.Outcome.AlreadyLocked => (AuditActions.LoginRefusedLocked, "locked_out"),
                _ => (AuditActions.LoginFailed, "wrong_password"),
            };
            await RecordAsync(action, user.Id.Value, reason, command.Identifier, cancellationToken).ConfigureAwait(false);
            return Result.Failure<AuthResult>(recorded.Value == FailedLogins.Outcome.Counted
                ? UserErrors.InvalidCredentials
                : UserErrors.LockedOut(user.LockoutEndUtc!.Value));
        }

        var upgradedHash = check == PasswordCheck.SuccessRehashNeeded ? passwordHasher.Hash(command.Password) : null;
        var device = command.Device with { DeviceName = command.DeviceName };
        var attempt = 0;

        // Optimistic (row version on the account): if a parallel request locked the account or changed the password after
        // we read it, this save conflicts, the retry re-reads the account and decides again (no lockout bypass).
        var result = await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                if (attempt++ > 0)
                {
                    await unitOfWork.ReloadAsync(user, ct).ConfigureAwait(false);
                    if (!string.Equals(user.PasswordHash, checkedHash, StringComparison.Ordinal))
                    {
                        return Result.Failure<AuthResult>(UserErrors.InvalidCredentials);
                    }
                }

                var allowed = user.EnsureCanSignIn(now);
                if (allowed.IsFailure)
                {
                    return Result.Failure<AuthResult>(allowed.Error);
                }

                if (upgradedHash is not null)
                {
                    user.UpgradePasswordHash(upgradedHash);
                }

                user.RecordSuccessfulLogin(now);
                var started = await sessionIssuer.StartAsync(user, clientType, device, now, ct).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success(started);
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (result.IsSuccess)
        {
            await RecordAsync(AuditActions.LoginSucceeded, user.Id.Value, clientType.ToString(), command.Identifier, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>Audit row + metric for every sign-in attempt (the identifier is partly hidden by the audit log).</summary>
    private Task RecordAsync(string action, Guid? userId, string reason, string? identifier, CancellationToken cancellationToken)
    {
        SouqTelemetry.Logins.Add(1, new KeyValuePair<string, object?>("outcome", action[(action.LastIndexOf('.') + 1)..]));
        return audit.RecordAsync(
            action,
            "User",
            userId?.ToString(),
            new Dictionary<string, string?> { ["reason"] = reason, ["identifier"] = identifier },
            actorUserId: userId,
            cancellationToken: cancellationToken);
    }
}
