namespace SouqSharm.Identity.Infrastructure.Maintenance;

/// <summary>Configuration section "Identity:Cleanup" (review H4).</summary>
public sealed class IdentityCleanupSettings
{
    public const string SectionName = "Identity:Cleanup";

    /// <summary>Off switch without a deploy.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Expired or revoked rows older than this many days are deleted.</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>Most abandoned registrations released in one run.</summary>
    public int AbandonedBatchSize { get; set; } = 500;
}
