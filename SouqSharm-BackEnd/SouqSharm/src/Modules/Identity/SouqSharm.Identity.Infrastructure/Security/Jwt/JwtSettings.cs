namespace SouqSharm.Identity.Infrastructure.Security.Jwt;

/// <summary>
/// Configuration section "Identity:Jwt". Keys are ECDSA P-256 (ES256) in PEM.
/// Rotation: add the new key as Active, keep the old one (PublicKeyPem is enough) until every token it signed has
/// expired (access token lifetime), then remove it. Never put private keys in appsettings: use environment
/// variables / a secret store (Identity__Jwt__SigningKeys__0__PrivateKeyPem).
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Identity:Jwt";

    public List<JwtKeySettings> SigningKeys { get; set; } = [];

    /// <summary>Development only: with no keys configured, create a temporary key at startup (tokens die on restart).</summary>
    public bool AllowDevelopmentKey { get; set; }
}

public sealed class JwtKeySettings
{
    /// <summary>The token header's "kid" (e.g. "2026-11-a"). Unique, never reused.</summary>
    public string KeyId { get; set; } = string.Empty;

    /// <summary>Signs new tokens. Exactly one key is active.</summary>
    public bool Active { get; set; }

    /// <summary>EC private key (PKCS#8 or SEC1 PEM). Required for the active key.</summary>
    public string? PrivateKeyPem { get; set; }

    /// <summary>EC public key PEM, enough for a retired key that only verifies old tokens.</summary>
    public string? PublicKeyPem { get; set; }
}
