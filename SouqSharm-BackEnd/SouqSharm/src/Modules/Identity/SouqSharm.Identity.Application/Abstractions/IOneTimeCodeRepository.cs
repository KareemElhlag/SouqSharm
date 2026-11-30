using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;

namespace SouqSharm.Identity.Application.Abstractions;

public interface IOneTimeCodeRepository
{
    /// <summary>The newest code of this purpose that can still be used (older ones were invalidated when it was issued).</summary>
    Task<OneTimeCode?> GetLatestUsableAsync(UserId userId, OtpPurpose purpose, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OneTimeCode>> ListUsableAsync(UserId userId, OtpPurpose purpose, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<DateTimeOffset?> LastIssuedAtAsync(string destination, OtpPurpose purpose, CancellationToken cancellationToken = default);

    Task<int> CountIssuedSinceAsync(string destination, OtpPurpose purpose, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Wrong guesses on this account's codes of this purpose issued since <paramref name="since"/>.</summary>
    Task<int> CountFailedAttemptsSinceAsync(UserId userId, OtpPurpose purpose, DateTimeOffset since, CancellationToken cancellationToken = default);

    void Add(OneTimeCode code);
}

/// <summary>
/// Keyed hash (HMAC-SHA256 with a server secret) of a code bound to its purpose and destination.
/// A 6-digit code has only a million values: a plain hash would be reversed instantly from a database dump; without
/// the key it cannot be.
/// </summary>
public interface IOtpHasher
{
    string Hash(string code, OtpPurpose purpose, string destination);
}
