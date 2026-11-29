using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

/// <summary>An email address. Equality and uniqueness use <see cref="Normalized"/> (case-insensitive).</summary>
public sealed partial class Email : ValueObject
{
    public const int MaxLength = 256;

    private Email(string value)
    {
        Value = value;
        Normalized = value.ToUpperInvariant();
    }

    public string Value { get; }

    public string Normalized { get; }

    public static Result<Email> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength || !Pattern().IsMatch(trimmed))
        {
            return ValueObjectErrors.InvalidEmail;
        }

        return new Email(trimmed);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Normalized;
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Pattern();
}
