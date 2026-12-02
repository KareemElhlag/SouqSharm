using System.Globalization;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Domain.Stores;

/// <summary>Public store number "SS-123456" (6+ digits). The number itself comes from a database sequence later.</summary>
public sealed class StoreNumber : ValueObject
{
    public const string Prefix = "SS-";

    private StoreNumber(string value) => Value = value;

    public string Value { get; }

    public static Result<StoreNumber> From(long sequenceValue) =>
        sequenceValue < 100_000
            ? StoreErrors.StoreNumberInvalid
            : new StoreNumber(Prefix + sequenceValue.ToString(CultureInfo.InvariantCulture));

    public static Result<StoreNumber> Create(string? value)
    {
        var text = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!text.StartsWith(Prefix, StringComparison.Ordinal)
            || text.Length < Prefix.Length + 6
            || text.Length > Prefix.Length + 12
            || !text[Prefix.Length..].All(char.IsAsciiDigit))
        {
            return StoreErrors.StoreNumberInvalid;
        }

        return new StoreNumber(text);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }
}
