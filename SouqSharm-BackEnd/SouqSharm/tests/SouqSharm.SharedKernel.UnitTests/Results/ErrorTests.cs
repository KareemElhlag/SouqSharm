using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class ErrorTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankCode(string code)
    {
        Assert.Throws<ArgumentException>(() => new Error(code));
    }

    [Fact]
    public void Constructor_StoresCodeAndParameters()
    {
        var error = new Error("SK.Currency.NotSupported", ("code", "XYZ"));

        Assert.Equal("SK.Currency.NotSupported", error.Code);
        Assert.Equal("XYZ", Assert.Single(error.Parameters).Value);
        Assert.Null(error.Field);
    }

    [Fact]
    public void Errors_WithSameContent_AreEqual()
    {
        var a = new Error("SK.Money.CurrencyMismatch", ("left", "EGP"), ("right", "USD"));
        var b = new Error("SK.Money.CurrencyMismatch", ("right", "USD"), ("left", "EGP"));

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Errors_WithDifferentParameters_AreNotEqual()
    {
        var a = new Error("SK.Currency.NotSupported", ("code", "XYZ"));
        var b = new Error("SK.Currency.NotSupported", ("code", "ABC"));

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ForField_ReturnsCopyWithField_AndKeepsOriginal()
    {
        var original = new Error("SK.Money.Negative");

        var withField = original.ForField("price.amount");

        Assert.Equal("price.amount", withField.Field);
        Assert.Equal(original.Code, withField.Code);
        Assert.Null(original.Field);
        Assert.NotEqual(original, withField);
    }

    [Fact]
    public void ValidationError_UsesGeneralValidationCode_AndCollectsOnlyFailures()
    {
        var amount = MoneyErrorsFor("price.amount");
        var currency = new Error("SK.Currency.Empty").ForField("price.currency");

        var error = ValidationError.FromResults([Result.Success(), Result.Failure(amount), Result.Failure(currency)]);

        Assert.Equal(SharedKernelErrorCodes.General.Validation, error.Code);
        Assert.Equal(new[] { amount, currency }, error.Errors);
        Assert.Equal(new[] { "price.amount", "price.currency" }, error.Errors.Select(e => e.Field ?? string.Empty));
    }

    private static Error MoneyErrorsFor(string field) => new Error("SK.Money.Negative").ForField(field);
}
