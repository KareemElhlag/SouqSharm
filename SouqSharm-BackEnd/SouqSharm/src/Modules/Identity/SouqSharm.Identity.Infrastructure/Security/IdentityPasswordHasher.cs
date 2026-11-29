using Microsoft.AspNetCore.Identity;
using SouqSharm.Identity.Application.Abstractions;

namespace SouqSharm.Identity.Infrastructure.Security;

/// <summary>
/// Microsoft's ASP.NET Core Identity hasher on its own (no Identity framework): PBKDF2-HMAC-SHA512, 128-bit salt,
/// 100,000 iterations, format versioned in the hash so stronger settings later trigger a rehash on login.
/// </summary>
internal sealed class IdentityPasswordHasher : IPasswordHasher
{
    // The Microsoft hasher ignores the user argument; one shared placeholder keeps its API happy.
    private static readonly object User = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return _hasher.HashPassword(User, password);
    }

    public PasswordCheck Verify(string passwordHash, string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(passwordHash);
        ArgumentNullException.ThrowIfNull(password);

        return _hasher.VerifyHashedPassword(User, passwordHash, password) switch
        {
            PasswordVerificationResult.Success => PasswordCheck.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
            _ => PasswordCheck.Failed,
        };
    }
}
