using System.Globalization;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// A non-negative amount in a specific currency (prices, totals, fees).
/// Signed ledger amounts (balances, adjustments) will get their own type in the accounting module.
/// </summary>
public sealed class Money : ValueObject
{
    private Money(decimal amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public static Money Zero(Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return new Money(0m, currency);
    }

    public static Result<Money> Create(decimal amount, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);

        if (amount < 0)
        {
            return MoneyErrors.Negative;
        }

        if (decimal.Round(amount, currency.DecimalPlaces) != amount)
        {
            return MoneyErrors.TooManyDecimals(currency);
        }

        return new Money(amount, currency);
    }

    public Result<Money> Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (other.Currency != Currency)
        {
            return MoneyErrors.CurrencyMismatch(Currency, other.Currency);
        }

        return new Money(Amount + other.Amount, Currency);
    }

    public Result<Money> Subtract(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (other.Currency != Currency)
        {
            return MoneyErrors.CurrencyMismatch(Currency, other.Currency);
        }

        var amount = Amount - other.Amount;
        if (amount < 0)
        {
            return MoneyErrors.Negative;
        }

        return new Money(amount, Currency);
    }

    /// <summary>Multiplies (quantity, percentage...) and rounds half away from zero.</summary>
    public Result<Money> Multiply(decimal factor)
    {
        if (factor < 0)
        {
            return MoneyErrors.Negative;
        }

        var amount = decimal.Round(Amount * factor, Currency.DecimalPlaces, MidpointRounding.AwayFromZero);
        return new Money(amount, Currency);
    }

    public override string ToString() =>
        $"{Amount.ToString("N" + Currency.DecimalPlaces, CultureInfo.InvariantCulture)} {Currency.Code}";

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}

public static class MoneyErrors
{
    public static readonly Error Negative = new(SharedKernelErrorCodes.Money.Negative);

    public static Error TooManyDecimals(Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return new Error(
            SharedKernelErrorCodes.Money.TooManyDecimals,
            ("decimalPlaces", currency.DecimalPlaces.ToString(CultureInfo.InvariantCulture)),
            ("currency", currency.Code));
    }

    public static Error CurrencyMismatch(Currency left, Currency right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new Error(
            SharedKernelErrorCodes.Money.CurrencyMismatch,
            ("left", left.Code),
            ("right", right.Code));
    }
}
