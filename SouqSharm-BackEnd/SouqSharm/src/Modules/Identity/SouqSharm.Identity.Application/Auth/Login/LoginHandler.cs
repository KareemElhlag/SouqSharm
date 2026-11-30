using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Auth.Login;

/// <summary>
/// Password sign-in. Same answer and same time for "no such account" and "wrong password" (no account discovery);
/// a locked account is refused before the password is checked (no brute force during lockout);
/// suspended/closed is only revealed after a correct password.
/// </summary>
internal sealed class LoginHandler(
    AccountLookup accounts,
    IUserRepository users,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer,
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
            return Result.Failure<AuthResult>(UserErrors.InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            return Result.Failure<AuthResult>(UserErrors.LockedOut(user.LockoutEndUtc!.Value));
        }

        var check = passwordHasher.Verify(user.PasswordHash, command.Password);
        if (check == PasswordCheck.Failed)
        {
            await FailedLogins.RecordAsync(user, users, unitOfWork, now, cancellationToken).ConfigureAwait(false);
            return Result.Failure<AuthResult>(user.IsLockedOut(now)
                ? UserErrors.LockedOut(user.LockoutEndUtc!.Value)
                : UserErrors.InvalidCredentials);
        }

        var allowed = user.EnsureCanSignIn(now);
        if (allowed.IsFailure)
        {
            return Result.Failure<AuthResult>(allowed.Error);
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            user.UpgradePasswordHash(passwordHasher.Hash(command.Password));
        }

        user.RecordSuccessfulLogin(now);
        var device = command.Device with { DeviceName = command.DeviceName };
        var result = await sessionIssuer.StartAsync(user, clientType, device, now, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }
}
