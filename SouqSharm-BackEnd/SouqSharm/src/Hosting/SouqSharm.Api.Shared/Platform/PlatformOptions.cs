namespace SouqSharm.Api.Shared.Platform;

/// <summary>Settings for the shared HTTP pipeline, bound from the "Platform" configuration section.</summary>
public sealed class PlatformOptions
{
    public const string SectionName = "Platform";

    public CorsSettings Cors { get; set; } = new();

    public RateLimitSettings RateLimiting { get; set; } = new();

    public CompressionSettings Compression { get; set; } = new();
}

public sealed class CorsSettings
{
    /// <summary>Exact origins allowed to call the API from a browser. Empty = no cross-origin calls.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>All values must be &gt; 0 (validated at startup).</summary>
public sealed class RateLimitSettings
{
    /// <summary>Requests per client per window for every endpoint.</summary>
    public int PermitLimit { get; set; } = 100;

    public int WindowSeconds { get; set; } = 60;

    /// <summary>Limit for sensitive endpoints (OTP, login) using <see cref="RateLimitPolicies.Strict"/>.</summary>
    public int StrictPermitLimit { get; set; } = 5;

    public int StrictWindowSeconds { get; set; } = 60;

    /// <summary>New accounts per client using <see cref="RateLimitPolicies.Registration"/> (default 5 per 15 minutes).</summary>
    public int RegistrationPermitLimit { get; set; } = 5;

    public int RegistrationWindowSeconds { get; set; } = 900;
}

public sealed class CompressionSettings
{
    /// <summary>
    /// Off by default: compressing HTTPS responses that mix secrets and user input can enable BREACH-style attacks.
    /// Turn on only when responses carry no secrets, or let the reverse proxy compress.
    /// </summary>
    public bool EnableForHttps { get; set; }
}

/// <summary>Named rate-limit policies for <c>RequireRateLimiting(...)</c>.</summary>
public static class RateLimitPolicies
{
    public const string Strict = "strict";

    /// <summary>Account creation: few per client per long window (stops mass sign-up by one client).</summary>
    public const string Registration = "registration";
}
