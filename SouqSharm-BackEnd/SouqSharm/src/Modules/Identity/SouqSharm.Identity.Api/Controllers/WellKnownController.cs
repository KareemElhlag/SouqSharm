using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Infrastructure.Security.Jwt;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>
/// Public discovery documents, so other services (and future microservices) verify SouqSharm tokens with the public
/// keys alone — the private key never leaves Identity.
/// </summary>
[Route(".well-known")]
[AllowAnonymous]
public sealed class WellKnownController(JwtKeyRing keys, AuthSettings settings) : IdentityControllerBase
{
    /// <summary>JSON Web Key Set (RFC 7517): the public keys by kid. Includes retired keys still inside their tokens' lifetime.</summary>
    [HttpGet("jwks.json")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public IActionResult Jwks() => Ok(new
    {
        keys = keys.PublicKeys.Select(k => new { kty = k.Kty, crv = k.Crv, x = k.X, y = k.Y, kid = k.Kid, use = k.Use, alg = k.Alg }),
    });

    /// <summary>Minimal OpenID-style metadata: issuer, where the keys are, what is signed how.</summary>
    [HttpGet("openid-configuration")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public IActionResult Configuration()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        return Ok(new
        {
            issuer = settings.Issuer,
            jwks_uri = $"{baseUrl}/.well-known/jwks.json",
            token_endpoint = $"{baseUrl}/api/identity/auth/login",
            id_token_signing_alg_values_supported = new[] { "ES256" },
            access_token_signing_alg_values_supported = new[] { "ES256" },
            claims_supported = new[]
            {
                SouqClaimTypes.Subject, SouqClaimTypes.SessionId, SouqClaimTypes.TokenId, SouqClaimTypes.AccountType,
                SouqClaimTypes.StoreNumber, SouqClaimTypes.Verified, SouqClaimTypes.Language,
                SouqClaimTypes.AuthenticationMethods, SouqClaimTypes.AuthenticationTime,
            },
        });
    }
}
