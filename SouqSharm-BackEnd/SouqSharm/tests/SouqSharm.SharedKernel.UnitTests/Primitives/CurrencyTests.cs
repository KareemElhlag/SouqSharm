using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class CurrencyTests
{
    [Theory]
    [InlineData("EGP")]
    [InlineData("egp")]
    [InlineData(" EGP ")]
    public void FromCode_KnownCode_ReturnsCurrency(string code)
    {
        var result = Currency.FromCode(code);

        Assert.True(result.IsSuccess);
        Assert.Same(Currency.EGP, result.Value);
    }

    [Fact]
    public void FromCode_UnknownCode_Fails()
    {
        var error = Currency.FromCode("XYZ").Error;

        Assert.Equal(SharedKernelErrorCodes.Currency.NotSupported, error.Code);
        Assert.Equal("XYZ", error.Parameters["code"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FromCode_Empty_Fails(string? code)
    {
        Assert.Equal(SharedKernelErrorCodes.Currency.Empty, Currency.FromCode(code).Error.Code);
    }
}
