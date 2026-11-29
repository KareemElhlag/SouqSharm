namespace SouqSharm.Identity.Application.Registration.Common;

/// <summary>Configuration section "Identity:Registration".</summary>
public sealed class RegistrationSettings
{
    public const string SectionName = "Identity:Registration";

    /// <summary>The terms & privacy version the client must show and the user must accept (e.g. "2026-11").</summary>
    public string TermsVersion { get; set; } = "2026-11";

    /// <summary>An account never verified for this many days no longer reserves its email/phone.</summary>
    public int UnverifiedAccountTtlDays { get; set; } = 7;
}
