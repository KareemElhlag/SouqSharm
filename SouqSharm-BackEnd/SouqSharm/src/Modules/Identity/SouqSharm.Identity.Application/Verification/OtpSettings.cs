namespace SouqSharm.Identity.Application.Verification;

/// <summary>Configuration section "Identity:Otp".</summary>
public sealed class OtpSettings
{
    public const string SectionName = "Identity:Otp";

    public int CodeLength { get; set; } = 6;

    public int LifetimeMinutes { get; set; } = 10;

    /// <summary>Wrong guesses before the code dies.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Minimum wait between two codes to the same destination (SMS cost, flooding).</summary>
    public int ResendCooldownSeconds { get; set; } = 60;

    public int MaxCodesPerHour { get; set; } = 5;

    /// <summary>Codes per destination and purpose in 24 hours: caps how many codes an attacker can make the system issue.</summary>
    public int MaxCodesPerDay { get; set; } = 10;

    /// <summary>
    /// Wrong guesses per account and purpose in 24 hours, across all its codes. When reached, every further guess is
    /// refused with the same "invalid code" answer (even a right one) until the window moves: without this, 5 codes an
    /// hour × 5 guesses each gave an attacker ~600 guesses a day against a 6-digit code.
    /// </summary>
    public int MaxFailedVerificationsPerDay { get; set; } = 10;

    /// <summary>Last SMS line "@domain #code" lets Android/iOS/Chrome fill the code in automatically (WebOTP).</summary>
    public string WebOtpDomain { get; set; } = "souqsharm.com";

    /// <summary>HMAC key for code hashes (≥ 32 random bytes, base64). Secret store in production.</summary>
    public string? Pepper { get; set; }

    public TimeSpan Lifetime => TimeSpan.FromMinutes(LifetimeMinutes);
}
