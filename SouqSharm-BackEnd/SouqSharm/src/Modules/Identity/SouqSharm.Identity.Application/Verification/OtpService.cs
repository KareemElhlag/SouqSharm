using System.Globalization;
using System.Security.Cryptography;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Notifications;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Identity.Application.Verification;

/// <summary>
/// Issue and check one-time codes. Guards: cooldown and hourly cap per destination, one live code per purpose,
/// limited guesses, expiry, keyed hashes, and race-safe counting (concurrency tokens).
/// Messages are queued after the save, so the request never waits for the provider.
/// </summary>
public sealed class OtpService(
    IOneTimeCodeRepository codes,
    IOtpHasher hasher,
    IIdentityUnitOfWork unitOfWork,
    IOutgoingMessageQueue messages,
    INotificationService notifications,
    OtpSettings settings,
    IClock clock)
{
    /// <summary>
    /// Issues a code and queues the message. Cooldown, hourly and daily caps are checked and the code inserted under an
    /// advisory lock per destination and purpose (review M4): parallel requests run one at a time, so they cannot all
    /// pass the checks. The message is queued after the commit (post-commit action: never on rollback, never twice).
    /// </summary>
    public async Task<Result> SendAsync(User user, OtpPurpose purpose, OtpChannel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        // A merchant may have only one of the two: no address for this channel, no code.
        var destination = channel == OtpChannel.Email ? user.Email?.Value.ToLowerInvariant() : user.PhoneNumber?.Value;
        if (destination is null)
        {
            return OtpErrors.NoDestination;
        }

        var userId = user.Id;
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                await unitOfWork.AcquireAdvisoryLockAsync(SendLockKey(purpose, destination), cancellationToken: ct).ConfigureAwait(false);
                var now = clock.UtcNow;

                var last = await codes.LastIssuedAtAsync(destination, purpose, ct).ConfigureAwait(false);
                if (last is not null)
                {
                    var wait = last.Value.AddSeconds(settings.ResendCooldownSeconds) - now;
                    if (wait > TimeSpan.Zero)
                    {
                        return OtpErrors.TooSoon((int)Math.Ceiling(wait.TotalSeconds));
                    }
                }

                if (await codes.CountIssuedSinceAsync(destination, purpose, now.AddHours(-1), ct).ConfigureAwait(false) >= settings.MaxCodesPerHour
                    || await codes.CountIssuedSinceAsync(destination, purpose, now.AddDays(-1), ct).ConfigureAwait(false) >= settings.MaxCodesPerDay)
                {
                    return OtpErrors.LimitReached;
                }

                foreach (var older in await codes.ListUsableAsync(userId, purpose, now, ct).ConfigureAwait(false))
                {
                    older.Invalidate(now);
                }

                var code = NewCode(settings.CodeLength);
                codes.Add(OneTimeCode.Issue(userId, purpose, channel, destination, hasher.Hash(code, purpose, destination), now, settings.Lifetime));
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

                unitOfWork.EnqueuePostCommitAction(post => (channel == OtpChannel.Email
                    ? messages.QueueEmailAsync(
                        OtpMessages.Email(purpose, user.PreferredLanguage, user.Email!.Value, code, settings.LifetimeMinutes),
                        Secret(now),
                        post)
                    : messages.QueueSmsAsync(
                        OtpMessages.Sms(purpose, user.PreferredLanguage, user.PhoneNumber!.Value, code, settings.LifetimeMinutes, settings.WebOtpDomain),
                        Secret(now),
                        post)).AsTask());
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks <paramref name="code"/> against the user's live code for <paramref name="purpose"/> and saves the outcome.
    /// Guesses for one account and purpose run one at a time (advisory lock), so the per-code attempt limit and the daily
    /// guess budget are exact under parallel requests. A wrong guess is committed even though the result is a failure.
    /// Inside a caller's transaction (password reset, email confirmation) it joins it: a success is committed together
    /// with the caller's change; the caller must use <c>RollbackOnFailure = false</c> so wrong guesses stay counted.
    /// </summary>
    public async Task<Result> VerifyAsync(User user, OtpPurpose purpose, string? code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        var guess = code?.Trim();
        if (string.IsNullOrEmpty(guess) || guess.Length != settings.CodeLength || !guess.All(char.IsAsciiDigit))
        {
            return OtpErrors.Invalid;
        }

        var userId = user.Id;
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                await unitOfWork.AcquireAdvisoryLockAsync(VerifyLockKey(userId, purpose), cancellationToken: ct).ConfigureAwait(false);
                var now = clock.UtcNow;

                // Guess budget per account (all codes of this purpose in 24 h). Same answer as a wrong code: no hint either way.
                if (await codes.CountFailedAttemptsSinceAsync(userId, purpose, now.AddDays(-1), ct).ConfigureAwait(false) >= settings.MaxFailedVerificationsPerDay)
                {
                    return OtpErrors.Invalid;
                }

                var current = await codes.GetLatestUsableAsync(userId, purpose, now, ct).ConfigureAwait(false);
                if (current is null)
                {
                    return OtpErrors.Invalid;
                }

                var result = current.Verify(hasher.Hash(guess, purpose, current.Destination), now, settings.MaxAttempts);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return result;
            },
            new TransactionOptions { RollbackOnFailure = false, ConflictError = OtpErrors.Invalid },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>In-app + email (template <c>ID.Password.Changed</c>), through the shared notification engine.</summary>
    public async Task NotifyPasswordChangedAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var time = clock.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        await notifications.NotifyAsync(
            new NotificationRequest(user.Id.Value, IdentityNotifications.PasswordChanged, new Dictionary<string, string> { ["time"] = time }),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The code dies with its lifetime: an email that could not leave in time is not sent, and the code is wiped.</summary>
    private OutgoingMessageOptions Secret(DateTimeOffset now) => new(now + settings.Lifetime, ContainsSecret: true);

    private static string SendLockKey(OtpPurpose purpose, string destination) => $"identity:otp-send:{purpose}:{destination}";

    private static string VerifyLockKey(UserId userId, OtpPurpose purpose) => $"identity:otp-verify:{userId.Value}:{purpose}";

    private static string NewCode(int length)
    {
        var max = (int)Math.Pow(10, length);
        return RandomNumberGenerator.GetInt32(0, max).ToString(new string('0', length), CultureInfo.InvariantCulture);
    }
}
