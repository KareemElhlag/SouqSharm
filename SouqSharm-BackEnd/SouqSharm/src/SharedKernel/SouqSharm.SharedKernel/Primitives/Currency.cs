using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Primitives;

/// <summary>ISO 4217 currency supported by the platform. EGP is the base currency (pending business sign-off).</summary>
public sealed class Currency : ValueObject
{
    public static readonly Currency EGP = new("EGP", 2);
    public static readonly Currency USD = new("USD", 2);
    public static readonly Currency EUR = new("EUR", 2);
    public static readonly Currency RUB = new("RUB", 2);

    private static readonly Dictionary<string, Currency> Supported =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [EGP.Code] = EGP,
            [USD.Code] = USD,
            [EUR.Code] = EUR,
            [RUB.Code] = RUB,
        };

    private Currency(string code, int decimalPlaces)
    {
        Code = code;
        DecimalPlaces = decimalPlaces;
    }

    public string Code { get; }

    public int DecimalPlaces { get; }

    public static IReadOnlyCollection<Currency> All => Supported.Values;

    public static Result<Currency> FromCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return CurrencyErrors.Empty;
        }

        if (Supported.TryGetValue(code.Trim(), out var currency))
        {
            return currency;
        }

        return CurrencyErrors.NotSupported(code);
    }

    public override string ToString() => Code;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Code;
    }
}

public static class CurrencyErrors
{
    public static readonly Error Empty = new(SharedKernelErrorCodes.Currency.Empty);

    public static Error NotSupported(string code) =>
        new(SharedKernelErrorCodes.Currency.NotSupported, ("code", code));
}
