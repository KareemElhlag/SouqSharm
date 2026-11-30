using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>
/// Counts a wrong password even when other requests hit the same account at the same moment. The users row has a
/// row version: a save that lost the race is retried on top of the fresh values, so every failure is counted and
/// parallel guessing cannot skip the lockout. After <see cref="MaxSaveAttempts"/> lost races the conflict surfaces
/// (409), which also gives the caller no answer.
/// </summary>
internal static class FailedLogins
{
    public const int MaxSaveAttempts = 5;

    public static async Task RecordAsync(
        User user,
        IUserRepository users,
        IIdentityUnitOfWork unitOfWork,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        for (var attempt = 1; ; attempt++)
        {
            user.RecordFailedLogin(now);
            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (ConcurrencyConflictException) when (attempt < MaxSaveAttempts)
            {
                await users.ReloadAsync(user, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
