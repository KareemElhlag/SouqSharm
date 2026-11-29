using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class MoneyTests
{
    [Fact]
    public void Create_WithValidAmount_Succeeds()
    {
        var result = Money.Create(150.25m, Currency.EGP);

        Assert.True(result.IsSuccess);
        Assert.Equal(150.25m, result.Value.Amount);
        Assert.Equal(Currency.EGP, result.Value.Currency);
    }

    [Fact]
    public void Create_WithNegativeAmount_Fails()
    {
        var result = Money.Create(-1m, Currency.EGP);

        Assert.Equal(SharedKernelErrorCodes.Money.Negative, result.Error.Code);
    }

    [Fact]
    public void Create_WithTooManyDecimals_Fails()
    {
        var result = Money.Create(10.123m, Currency.EGP);

        Assert.Equal(SharedKernelErrorCodes.Money.TooManyDecimals, result.Error.Code);
        Assert.Equal("2", result.Error.Parameters["decimalPlaces"]);
        Assert.Equal("EGP", result.Error.Parameters["currency"]);
    }

    [Fact]
    public void Add_SameCurrency_SumsAmounts()
    {
        var a = Money.Create(100m, Currency.EGP).Value;
        var b = Money.Create(50.50m, Currency.EGP).Value;

        var sum = a.Add(b);

        Assert.Equal(150.50m, sum.Value.Amount);
    }

    [Fact]
    public void Add_DifferentCurrencies_Fails()
    {
        var egp = Money.Create(100m, Currency.EGP).Value;
        var usd = Money.Create(10m, Currency.USD).Value;

        var result = egp.Add(usd);

        Assert.Equal(SharedKernelErrorCodes.Money.CurrencyMismatch, result.Error.Code);
        Assert.Equal("EGP", result.Error.Parameters["left"]);
        Assert.Equal("USD", result.Error.Parameters["right"]);
    }

    [Fact]
    public void Subtract_BelowZero_Fails()
    {
        var a = Money.Create(10m, Currency.EGP).Value;
        var b = Money.Create(20m, Currency.EGP).Value;

        Assert.Equal(SharedKernelErrorCodes.Money.Negative, a.Subtract(b).Error.Code);
    }

    [Fact]
    public void Multiply_RoundsHalfAwayFromZero()
    {
        var price = Money.Create(10.05m, Currency.EGP).Value;

        var half = price.Multiply(0.5m);

        Assert.Equal(5.03m, half.Value.Amount);
    }

    [Fact]
    public void Equality_IgnoresTrailingZeros()
    {
        var a = Money.Create(10.0m, Currency.EGP).Value;
        var b = Money.Create(10.00m, Currency.EGP).Value;

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void ToString_UsesCurrencyDecimals()
    {
        Assert.Equal("1,250.50 EGP", Money.Create(1250.5m, Currency.EGP).Value.ToString());
    }
}
