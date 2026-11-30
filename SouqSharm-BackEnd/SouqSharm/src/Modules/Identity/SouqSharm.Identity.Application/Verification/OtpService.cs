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
    public async Task<Result> SendAsync(User user, OtpPurpose purpose, OtpChannel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = clock.UtcNow;
        var destination = channel == OtpChannel.Email ? user.Email.Value.ToLowerInvariant() : user.PhoneNumber.Value;

        var last = await codes.LastIssuedAtAsync(destination, purpose, cancellationToken).ConfigureAwait(false);
        if (last is not null)
        {
            var wait = last.Value.AddSeconds(settings.ResendCooldownSeconds) - now;
            if (wait > TimeSpan.Zero)
            {
                return OtpErrors.TooSoon((int)Math.Ceiling(wait.TotalSeconds));
            }
        }

        if (await codes.CountIssuedSinceAsync(destination, purpose, now.AddHours(-1), cancellationToken).ConfigureAwait(false) >= settings.MaxCodesPerHour
            || await codes.CountIssuedSinceAsync(destination, purpose, now.AddDays(-1), cancellationToken).ConfigureAwait(false) >= settings.MaxCodesPerDay)
        {
            return OtpErrors.LimitReached;
        }

        foreach (var older in await codes.ListUsableAsync(user.Id, purpose, now, cancellationToken).ConfigureAwait(false))
        {
            older.Invalidate(now);
        }

        var code = NewCode(settings.CodeLength);
        codes.Add(OneTimeCode.Issue(user.Id, purpose, channel, destination, hasher.Hash(code, purpose, destination), now, settings.Lifetime));
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (channel == OtpChannel.Email)
        {
            await messages.QueueEmailAsync(
                OtpMessages.Email(purpose, user.PreferredLanguage, user.Email.Value, code, settings.LifetimeMinutes),
                Secret(now),
                cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await messages.QueueSmsAsync(
                OtpMessages.Sms(purpose, user.PreferredLanguage, user.PhoneNumber.Value, code, settings.LifetimeMinutes, settings.WebOtpDomain),
                Secret(now),
                cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }

    /// <summary>Checks <paramref name="code"/> against the user's live code for <paramref name="purpose"/> and saves the outcome.</summary>
    public async Task<Result> VerifyAsync(User user, OtpPurpose purpose, string? code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        var guess = code?.Trim();
        if (string.IsNullOrEmpty(guess) || guess.Length != settings.CodeLength || !guess.All(char.IsAsciiDigit))
        {
            return OtpErrors.Invalid;
        }

        var now = clock.UtcNow;

        // Guess budget per account (all codes of this purpose in 24 h). Same answer as a wrong code: no hint either way.
        if (await codes.CountFailedAttemptsSinceAsync(user.Id, purpose, now.AddDays(-1), cancellationToken).ConfigureAwait(false) >= settings.MaxFailedVerificationsPerDay)
        {
            return OtpErrors.Invalid;
        }

        var current = await codes.GetLatestUsableAsync(user.Id, purpose, now, cancellationToken).ConfigureAwait(false);
        if (current is null)
        {
            return OtpErrors.Invalid;
        }

        var result = current.Verify(hasher.Hash(guess, purpose, current.Destination), now, settings.MaxAttempts);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            // Another guess on the same code was saved first: this one does not count as a success.
            return OtpErrors.Invalid;
        }

        return result;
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

    private static string NewCode(int length)
    {
        var max = (int)Math.Pow(10, length);
        return RandomNumberGenerator.GetInt32(0, max).ToString(new string('0', length), CultureInfo.InvariantCulture);
    }
}
