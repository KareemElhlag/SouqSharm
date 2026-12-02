using SouqSharm.Listings.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Products;

/// <summary>EAN-8, UPC-A (12), EAN-13 or GTIN-14, with a valid check digit.</summary>
public sealed class Barcode : ValueObject
{
    private Barcode(string value) => Value = value;

    public string Value { get; }

    public static Result<Barcode> Create(string? value)
    {
        var digits = value?.Trim() ?? string.Empty;
        if (digits.Length is not (8 or 12 or 13 or 14) || !digits.All(char.IsAsciiDigit) || !HasValidCheckDigit(digits))
        {
            return ListingErrors.BarcodeInvalid;
        }

        return new Barcode(digits);
    }

    /// <summary>GS1 check digit: from the right (without the check digit), weights 3,1,3,1…</summary>
    private static bool HasValidCheckDigit(string digits)
    {
        var sum = 0;
        for (int i = digits.Length - 2, weight = 3; i >= 0; i--, weight = 4 - weight)
        {
            sum += (digits[i] - '0') * weight;
        }

        return (10 - (sum % 10)) % 10 == digits[^1] - '0';
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }
}

/// <summary>The merchant's own stock code (upper case), used to match stock files and integrations.</summary>
public sealed class Sku : ValueObject
{
    public const int MaxLength = 64;

    private Sku(string value) => Value = value;

    public string Value { get; }

    public static Result<Sku> Create(string? value)
    {
        var code = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code.Length is 0 or > MaxLength || !code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
        {
            return ListingErrors.SkuInvalid(MaxLength);
        }

        return new Sku(code);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }
}
