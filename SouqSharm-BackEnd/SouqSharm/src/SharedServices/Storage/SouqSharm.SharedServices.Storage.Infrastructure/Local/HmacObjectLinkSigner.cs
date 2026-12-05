using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Application.Abstractions;

namespace SouqSharm.SharedServices.Storage.Infrastructure.Local;

/// <summary>HMAC-SHA256 over "key\nexpires", base64url. Links never live longer than 7 days.</summary>
internal sealed class HmacObjectLinkSigner : IObjectLinkSigner
{
    private static readonly TimeSpan MaxLifetime = TimeSpan.FromDays(7);
    private readonly byte[] _key;

    public HmacObjectLinkSigner(StorageSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _key = string.IsNullOrWhiteSpace(settings.SigningKey)
            ? RandomNumberGenerator.GetBytes(32)
            : Convert.FromBase64String(settings.SigningKey);
        if (_key.Length < 32)
        {
            throw new InvalidOperationException("Storage:SigningKey must be at least 32 bytes (base64).");
        }
    }

    public string Sign(string key, long expiresAtUnixSeconds) =>
        Base64Url(HMACSHA256.HashData(_key, Payload(key, expiresAtUnixSeconds)));

    public bool IsValid(string key, long expiresAtUnixSeconds, string? signature, DateTimeOffset now)
    {
        var nowSeconds = now.ToUnixTimeSeconds();
        if (string.IsNullOrEmpty(signature) || expiresAtUnixSeconds < nowSeconds || expiresAtUnixSeconds > nowSeconds + (long)MaxLifetime.TotalSeconds)
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Sign(key, expiresAtUnixSeconds));
        var given = Encoding.ASCII.GetBytes(signature);
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }

    private static byte[] Payload(string key, long expires) =>
        Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{key}\n{expires}"));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
