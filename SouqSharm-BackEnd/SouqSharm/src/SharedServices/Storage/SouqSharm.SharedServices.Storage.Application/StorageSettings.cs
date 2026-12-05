namespace SouqSharm.SharedServices.Storage.Application;

/// <summary>Configuration section "Storage".</summary>
public sealed class StorageSettings
{
    public const string SectionName = "Storage";

    /// <summary>The upload endpoint refuses bodies above this before reading them; <see cref="MaxUploadBytes"/> must stay below.</summary>
    public const long HardMaxUploadBytes = 50L * 1024 * 1024;

    /// <summary>Largest upload accepted (default 10 MB).</summary>
    public long MaxUploadBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>How long a read link works (default 60 minutes).</summary>
    public int ReadUrlMinutes { get; set; } = 60;

    /// <summary>Uploads nobody claimed are deleted after this many hours (default 24).</summary>
    public int UnclaimedHours { get; set; } = 24;

    /// <summary>Local provider: the folder that holds the objects (default "App_Data/storage" under the app folder).</summary>
    public string LocalRootPath { get; set; } = Path.Combine("App_Data", "storage");

    /// <summary>
    /// Key for signing read links (base64, at least 32 bytes). Required outside Development; in Development a random
    /// key per run is used (links die on restart).
    /// </summary>
    public string? SigningKey { get; set; }

    /// <summary>Development only (appsettings.Development.json): without <see cref="SigningKey"/>, sign with a random key per run.</summary>
    public bool AllowDevelopmentSigningKey { get; set; }

    public void Validate()
    {
        if (MaxUploadBytes < 1024 || MaxUploadBytes > HardMaxUploadBytes)
        {
            throw new InvalidOperationException("Storage:MaxUploadBytes must be between 1 KB and 50 MB.");
        }

        if (ReadUrlMinutes is < 1 or > 7 * 24 * 60 || UnclaimedHours is < 1 or > 24 * 30)
        {
            throw new InvalidOperationException("Storage:ReadUrlMinutes must be 1 minute–7 days and Storage:UnclaimedHours 1 hour–30 days.");
        }

        if (string.IsNullOrWhiteSpace(SigningKey) && !AllowDevelopmentSigningKey)
        {
            throw new InvalidOperationException("Storage:SigningKey is required (base64, at least 32 bytes).");
        }

        if (string.IsNullOrWhiteSpace(LocalRootPath))
        {
            throw new InvalidOperationException("Storage:LocalRootPath is required.");
        }
    }
}
