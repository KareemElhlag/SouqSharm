using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

/// <summary>
/// An email address. ASCII only (no look-alike Unicode), local part at most 64 characters, no leading/trailing/double dots,
/// domain stored in lower case. Equality and uniqueness use <see cref="Normalized"/> (case-insensitive).
/// </summary>
public sealed partial class Email : ValueObject
{
    public const int MaxLength = 254;

    public const int MaxLocalPartLength = 64;

    private Email(string value)
    {
        Value = value;
        Normalized = value.ToUpperInvariant();
    }

    public string Value { get; }

    public string Normalized { get; }

    /// <summary>The part after "@", lower case (used for blocked-domain checks).</summary>
    public string Domain => Value[(Value.LastIndexOf('@') + 1)..];

    public static Result<Email> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength || !Pattern().IsMatch(trimmed))
        {
            return ValueObjectErrors.InvalidEmail;
        }

        var at = trimmed.LastIndexOf('@');
        var local = trimmed[..at];
        if (local.Length > MaxLocalPartLength || local.StartsWith('.') || local.EndsWith('.') || local.Contains("..", StringComparison.Ordinal))
        {
            return ValueObjectErrors.InvalidEmail;
        }

        return new Email(local + "@" + trimmed[(at + 1)..].ToLowerInvariant());
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Normalized;
    }

    // local: printable ASCII allowed by RFC 5322 (no quotes); domain: labels of letters/digits/hyphens, TLD of 2+ letters.
    [GeneratedRegex(@"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z]{2,63}$")]
    private static partial Regex Pattern();
}
