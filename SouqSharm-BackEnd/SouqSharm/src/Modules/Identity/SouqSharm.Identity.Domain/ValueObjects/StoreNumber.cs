using System.Globalization;
using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

/// <summary>
/// Human-friendly store identifier, e.g. "SS-104382". Generated from a database sequence;
/// shown in the dashboard and to support. Will become part of staff login later.
/// </summary>
public sealed partial class StoreNumber : ValueObject
{
    public const string Prefix = "SS-";

    private StoreNumber(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static StoreNumber FromSequence(long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        return new StoreNumber(string.Create(CultureInfo.InvariantCulture, $"{Prefix}{sequence:D6}"));
    }

    public static Result<StoreNumber> Create(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized) || !Pattern().IsMatch(normalized))
        {
            return ValueObjectErrors.InvalidStoreNumber;
        }

        return new StoreNumber(normalized);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    [GeneratedRegex(@"^SS-\d{6,}$")]
    private static partial Regex Pattern();
}
