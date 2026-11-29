using System.Security.Cryptography;
using System.Text;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Verification;

/// <summary>
/// A short numeric code sent to an email/phone. Stored as a keyed hash only. Valid once, for a few minutes,
/// for one purpose and one destination, with a small number of guesses; a newer code replaces older ones.
/// </summary>
public sealed class OneTimeCode : AggregateRoot<Guid>
{
    public const int MaxDestinationLength = 256;

    private OneTimeCode(
        Guid id,
        UserId userId,
        OtpPurpose purpose,
        OtpChannel channel,
        string destination,
        string codeHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
        : base(id)
    {
        UserId = userId;
        Purpose = purpose;
        Channel = channel;
        Destination = destination;
        CodeHash = codeHash;
        CreatedAtUtc = now;
        ExpiresAtUtc = expiresAt;
    }

    private OneTimeCode()
    {
        Destination = string.Empty;
        CodeHash = string.Empty;
    }

    public UserId UserId { get; private set; }

    public OtpPurpose Purpose { get; private set; }

    public OtpChannel Channel { get; private set; }

    /// <summary>Normalised email or E.164 phone the code was sent to.</summary>
    public string Destination { get; private set; }

    public string CodeHash { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    /// <summary>Replaced by a newer code or killed by too many wrong guesses.</summary>
    public DateTimeOffset? InvalidatedAtUtc { get; private set; }

    public static OneTimeCode Issue(
        UserId userId,
        OtpPurpose purpose,
        OtpChannel channel,
        string destination,
        string codeHash,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        return new OneTimeCode(Guid.CreateVersion7(), userId, purpose, channel, destination, codeHash, now, now + lifetime);
    }

    public bool IsUsable(DateTimeOffset now) => ConsumedAtUtc is null && InvalidatedAtUtc is null && now < ExpiresAtUtc;

    /// <summary>
    /// Checks a guess (already hashed the same way). Wrong guesses are counted; reaching
    /// <paramref name="maxAttempts"/> kills the code. Every failure gives the same error (no hint which part was wrong).
    /// </summary>
    public Result Verify(string guessHash, DateTimeOffset now, int maxAttempts)
    {
        ArgumentNullException.ThrowIfNull(guessHash);

        if (!IsUsable(now))
        {
            return OtpErrors.Invalid;
        }

        var matches = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(guessHash), Encoding.ASCII.GetBytes(CodeHash));
        if (!matches)
        {
            FailedAttempts++;
            if (FailedAttempts >= maxAttempts)
            {
                InvalidatedAtUtc = now;
                return OtpErrors.TooManyAttempts;
            }

            return OtpErrors.Invalid;
        }

        ConsumedAtUtc = now;
        return Result.Success();
    }

    public void Invalidate(DateTimeOffset now)
    {
        if (IsUsable(now))
        {
            InvalidatedAtUtc = now;
        }
    }
}
