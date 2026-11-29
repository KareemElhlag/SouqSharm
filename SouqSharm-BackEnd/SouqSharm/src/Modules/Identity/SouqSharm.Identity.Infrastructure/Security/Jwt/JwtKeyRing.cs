using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace SouqSharm.Identity.Infrastructure.Security.Jwt;

/// <summary>
/// The signing keys: one active (signs), the rest verify tokens signed before a rotation.
/// Built once at startup; bad configuration stops the application immediately.
/// </summary>
public sealed class JwtKeyRing : IDisposable
{
    public const string Algorithm = SecurityAlgorithms.EcdsaSha256;

    private readonly List<ECDsa> _owned = [];
    private readonly Dictionary<string, ECDsaSecurityKey> _byId = new(StringComparer.Ordinal);
    private readonly List<PublicJwk> _jwks = [];

    private JwtKeyRing()
    {
        SigningKey = null!;
    }

    /// <summary>The key that signs new tokens (its KeyId becomes the header's "kid").</summary>
    public ECDsaSecurityKey SigningKey { get; private set; }

    /// <summary>Public keys for /.well-known/jwks.json (never contains private parts).</summary>
    public IReadOnlyList<PublicJwk> PublicKeys => _jwks;

    public static JwtKeyRing Create(JwtSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var ring = new JwtKeyRing();

        if (settings.SigningKeys.Count == 0)
        {
            if (!settings.AllowDevelopmentKey)
            {
                throw new InvalidOperationException(
                    $"{JwtSettings.SectionName}:SigningKeys is empty. Configure an ES256 key (see docs/build/08-authentication.md).");
            }

            var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            ring.Add($"dev-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}", ecdsa, active: true);
            return ring;
        }

        if (settings.SigningKeys.Count(k => k.Active) != 1)
        {
            throw new InvalidOperationException($"{JwtSettings.SectionName}:SigningKeys must contain exactly one Active key.");
        }

        foreach (var key in settings.SigningKeys)
        {
            if (string.IsNullOrWhiteSpace(key.KeyId))
            {
                throw new InvalidOperationException($"{JwtSettings.SectionName}: every key needs a KeyId.");
            }

            var pem = key.Active ? key.PrivateKeyPem : key.PrivateKeyPem ?? key.PublicKeyPem;
            if (string.IsNullOrWhiteSpace(pem))
            {
                throw new InvalidOperationException($"{JwtSettings.SectionName}: key '{key.KeyId}' has no PEM (the active key needs PrivateKeyPem).");
            }

            var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(pem);
            if (ecdsa.KeySize != 256)
            {
                throw new InvalidOperationException($"{JwtSettings.SectionName}: key '{key.KeyId}' must be P-256 for ES256.");
            }

            ring.Add(key.KeyId.Trim(), ecdsa, key.Active);
        }

        return ring;
    }

    /// <summary>Validation key for a token header's kid (unknown kid → none → token rejected).</summary>
    public SecurityKey? Find(string? keyId) =>
        keyId is not null && _byId.TryGetValue(keyId, out var key) ? key : null;

    public void Dispose()
    {
        foreach (var ecdsa in _owned)
        {
            ecdsa.Dispose();
        }
    }

    private void Add(string keyId, ECDsa ecdsa, bool active)
    {
        if (_byId.ContainsKey(keyId))
        {
            throw new InvalidOperationException($"{JwtSettings.SectionName}: duplicate KeyId '{keyId}'.");
        }

        _owned.Add(ecdsa);
        var securityKey = new ECDsaSecurityKey(ecdsa) { KeyId = keyId };
        _byId[keyId] = securityKey;
        if (active)
        {
            SigningKey = securityKey;
        }

        var parameters = ecdsa.ExportParameters(includePrivateParameters: false);
        _jwks.Add(new PublicJwk(
            Kty: "EC",
            Crv: "P-256",
            X: Base64UrlEncoder.Encode(parameters.Q.X),
            Y: Base64UrlEncoder.Encode(parameters.Q.Y),
            Kid: keyId,
            Use: "sig",
            Alg: "ES256"));
    }
}

/// <summary>One entry of the JWKS document (RFC 7517), public parts only.</summary>
public sealed record PublicJwk(string Kty, string Crv, string X, string Y, string Kid, string Use, string Alg);
