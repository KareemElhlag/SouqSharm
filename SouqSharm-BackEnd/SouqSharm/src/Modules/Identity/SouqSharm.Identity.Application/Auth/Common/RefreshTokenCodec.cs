using System.Security.Cryptography;
using System.Text;

namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>
/// Refresh tokens are 256 random bits (base64url, opaque — not JWTs: they are only ever read by this server).
/// The database keeps SHA-256 of the token; the token itself exists only in the client.
/// </summary>
public static class RefreshTokenCodec
{
    public static (string Token, string Hash) New()
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token));
    }

    public static string Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return Base64Url(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
