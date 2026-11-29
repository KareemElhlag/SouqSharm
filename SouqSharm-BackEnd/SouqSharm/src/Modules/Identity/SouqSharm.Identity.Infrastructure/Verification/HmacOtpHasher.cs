using System.Security.Cryptography;
using System.Text;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Verification;

namespace SouqSharm.Identity.Infrastructure.Verification;

/// <summary>HMAC-SHA256(pepper, "purpose|destination|code"), base64url. The pepper is a server secret, never in the database.</summary>
internal sealed class HmacOtpHasher(byte[] pepper) : IOtpHasher
{
    public string Hash(string code, OtpPurpose purpose, string destination)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(destination);

        var data = Encoding.UTF8.GetBytes($"{(int)purpose}|{destination.ToLowerInvariant()}|{code}");
        var mac = HMACSHA256.HashData(pepper, data);
        return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
