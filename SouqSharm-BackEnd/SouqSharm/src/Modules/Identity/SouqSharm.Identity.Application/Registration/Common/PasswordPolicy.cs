using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Registration.Common;

/// <summary>
/// NIST SP 800-63B style: length matters, composition rules do not. 8–128 characters (any characters, spaces allowed),
/// not a known common/leaked password, not built from the user's own email or phone.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;

    /// <summary>Upper bound so nobody can make the server hash megabytes (hashing is deliberately slow).</summary>
    public const int MaxLength = 128;

    public static Result Validate(string? password, string? email, string? phoneE164)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
        {
            return new Error(IdentityErrorCodes.Password.TooShort, ("min", MinLength.ToString(CultureInfo.InvariantCulture)));
        }

        if (password.Length > MaxLength)
        {
            return new Error(IdentityErrorCodes.Password.TooLong, ("max", MaxLength.ToString(CultureInfo.InvariantCulture)));
        }

        if (CommonPasswords.Contains(password) || password.Distinct().Count() <= 2)
        {
            return new Error(IdentityErrorCodes.Password.TooCommon);
        }

        if (ContainsPersonalInfo(password, email, phoneE164))
        {
            return new Error(IdentityErrorCodes.Password.ContainsPersonalInfo);
        }

        return Result.Success();
    }

    private static bool ContainsPersonalInfo(string password, string? email, string? phoneE164)
    {
        var at = email?.IndexOf('@', StringComparison.Ordinal) ?? -1;
        if (at >= 4 && password.Contains(email![..at], StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // The national part of the phone (last 8 digits is enough to be recognisable).
        var digits = phoneE164?.TrimStart('+');
        return digits is { Length: >= 8 } && password.Contains(digits[^8..], StringComparison.Ordinal);
    }
}
