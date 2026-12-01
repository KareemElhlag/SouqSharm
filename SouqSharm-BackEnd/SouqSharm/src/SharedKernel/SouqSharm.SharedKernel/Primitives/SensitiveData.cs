namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// One list of what must never reach logs or the audit trail in clear text, used by both. A field whose name contains
/// one of <see cref="SecretNames"/> is replaced by <see cref="Redacted"/>; email addresses and phone numbers are
/// partly hidden (enough to tell them apart when supporting a user).
/// </summary>
public static class SensitiveData
{
    public const string Redacted = "***";

    /// <summary>Lower-case fragments of field names (password, passwordHash, refreshToken, codeHash, apiKey …).</summary>
    public static readonly string[] SecretNames =
        ["password", "secret", "token", "pepper", "securitystamp", "privatekey", "apikey", "authorization", "cookie", "hash", "cardnumber"];

    /// <summary>Short names that are secrets only as the whole name ("code" is an OTP; "activityCode" is not).</summary>
    public static readonly string[] ExactSecretNames = ["code", "otp", "pin", "cvv"];

    /// <summary>Lower-case fragments of field names that hold contact data (partly hidden, not removed).</summary>
    public static readonly string[] ContactNames = ["email", "phone", "recipient", "mobile", "identifier"];

    public static bool IsSecret(string? name) =>
        !string.IsNullOrEmpty(name)
        && (SecretNames.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase))
            || ExactSecretNames.Any(s => name.Equals(s, StringComparison.OrdinalIgnoreCase)));

    public static bool IsContact(string? name) =>
        !string.IsNullOrEmpty(name) && ContactNames.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase));

    /// <summary>The value as it may be written for a field called <paramref name="name"/>.</summary>
    public static string? Protect(string? name, string? value)
    {
        if (value is null)
        {
            return null;
        }

        if (IsSecret(name))
        {
            return Redacted;
        }

        return IsContact(name) ? MaskContact(value) : value;
    }

    /// <summary>"mona.hassan@example.com" → "mo***@example.com"; "+201001234567" → "+2010*****567".</summary>
    public static string MaskContact(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var at = value.IndexOf('@', StringComparison.Ordinal);
        if (at > 0)
        {
            return value[..Math.Min(2, at)] + Redacted + value[at..];
        }

        return value.Length > 8 ? value[..5] + new string('*', value.Length - 8) + value[^3..] : Redacted;
    }
}
