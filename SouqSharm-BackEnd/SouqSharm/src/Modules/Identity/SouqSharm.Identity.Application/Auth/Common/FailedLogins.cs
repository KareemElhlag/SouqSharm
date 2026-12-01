using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>
/// Counts a wrong password exactly once even when many requests hit the same account at the same moment (review C2).
/// Tool: pessimistic row lock on the account row (docs/build/12-concurrency-and-transactions.md). The lockout rule, its
/// event and the audit columns stay in <see cref="User.RecordFailedLogin"/>; an SQL "+1" would have to repeat them.
/// The caller checks the password (PBKDF2, slow) BEFORE this runs, never while the lock is held. Under the lock the
/// account is re-read, so a request that loaded it before a parallel lockout sees the lockout and does not count again.
/// </summary>
internal static class FailedLogins
{
    /// <summary>What happened to one wrong password.</summary>
    public enum Outcome
    {
        /// <summary>Counted; the account is not locked.</summary>
        Counted,

        /// <summary>Counted, and this failure locked the account.</summary>
        LockedNow,

        /// <summary>A parallel request locked the account first: not counted again.</summary>
        AlreadyLocked,
    }

    /// <summary>Records one failure under the row lock (GEN.Busy if the lock is not granted in time).</summary>
    public static async Task<Result<Outcome>> RecordAsync(
        User user,
        IIdentityUnitOfWork unitOfWork,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                await unitOfWork.LockForUpdateAsync(user, cancellationToken: ct).ConfigureAwait(false);
                if (user.IsLockedOut(now))
                {
                    return Result.Success(Outcome.AlreadyLocked);
                }

                user.RecordFailedLogin(now);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success(user.IsLockedOut(now) ? Outcome.LockedNow : Outcome.Counted);
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
