using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

/// <summary>
/// Phone number stored in E.164 (e.g. +201001234567). Spaces, dashes, dots and brackets are removed;
/// a leading "00" becomes "+". Local formats are rejected so numbers are unique across countries.
/// </summary>
public sealed partial class PhoneNumber : ValueObject
{
    private PhoneNumber(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<PhoneNumber> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ValueObjectErrors.InvalidPhone;
        }

        var compact = Separators().Replace(value.Trim(), string.Empty);
        if (compact.StartsWith("00", StringComparison.Ordinal))
        {
            compact = "+" + compact[2..];
        }

        if (!E164().IsMatch(compact))
        {
            return ValueObjectErrors.InvalidPhone;
        }

        return new PhoneNumber(compact);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    [GeneratedRegex(@"[\s\-\(\)\.]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex E164();
}
