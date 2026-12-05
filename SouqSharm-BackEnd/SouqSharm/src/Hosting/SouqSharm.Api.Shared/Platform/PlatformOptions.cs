namespace SouqSharm.Api.Shared.Platform;

/// <summary>Settings for the shared HTTP pipeline, bound from the "Platform" configuration section.</summary>
public sealed class PlatformOptions
{
    public const string SectionName = "Platform";

    public CorsSettings Cors { get; set; } = new();

    public RateLimitSettings RateLimiting { get; set; } = new();

    public CompressionSettings Compression { get; set; } = new();

    public ForwardedHeadersSettings ForwardedHeaders { get; set; } = new();
}

/// <summary>
/// Reverse proxy / load balancer in front of the API. Only the listed proxies are trusted to set X-Forwarded-For and
/// X-Forwarded-Proto; everyone else's headers are ignored. Without this, behind a proxy every client has the proxy's IP:
/// the per-client rate limits become one shared bucket and session devices record the wrong address.
/// Loopback is always trusted (a proxy on the same machine).
/// </summary>
public sealed class ForwardedHeadersSettings
{
    /// <summary>Exact proxy IPs, e.g. "10.0.0.5".</summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>Proxy networks in CIDR form, e.g. "10.0.0.0/8" (container or cloud load-balancer subnets).</summary>
    public string[] KnownNetworks { get; set; } = [];

    /// <summary>How many proxy hops to unwrap from X-Forwarded-For.</summary>
    public int ForwardLimit { get; set; } = 1;
}

public sealed class CorsSettings
{
    /// <summary>Exact origins allowed to call the API from a browser. Empty = no cross-origin calls.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>All values must be &gt; 0 (validated at startup).</summary>
public sealed class RateLimitSettings
{
    /// <summary>Requests per client per window for every endpoint (client = signed-in user, otherwise the IP).</summary>
    public int PermitLimit { get; set; } = 100;

    public int WindowSeconds { get; set; } = 60;

    /// <summary>Limit for sensitive endpoints (OTP, login) using <see cref="RateLimitPolicies.Strict"/>.</summary>
    public int StrictPermitLimit { get; set; } = 5;

    public int StrictWindowSeconds { get; set; } = 60;

    /// <summary>New accounts per client using <see cref="RateLimitPolicies.Registration"/> (default 5 per 15 minutes).</summary>
    public int RegistrationPermitLimit { get; set; } = 5;

    public int RegistrationWindowSeconds { get; set; } = 900;

    /// <summary>File uploads (POST api/files) per signed-in user per window.</summary>
    public int UploadPermitLimit { get; set; } = 30;

    public int UploadWindowSeconds { get; set; } = 60;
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

    /// <summary>File uploads: per user (stops one account from filling the storage).</summary>
    public const string Uploads = "uploads";
}
