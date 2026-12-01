namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>Section "Persistence": shared database behavior for every module.</summary>
public sealed class PersistenceSettings
{
    public const string SectionName = "Persistence";

    public static readonly PersistenceSettings Default = new();

    /// <summary>
    /// Extra attempts after a lost race (row-version conflict, serialization failure, deadlock) or a transient connection
    /// error. Bounded so a hot row under attack cannot keep a request retrying forever.
    /// </summary>
    public int MaxRetries { get; set; } = 3;
}
