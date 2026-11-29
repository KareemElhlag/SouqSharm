using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class LocalizedTextTests
{
    [Fact]
    public void Create_WithNoValues_Fails()
    {
        var result = LocalizedText.Create(new Dictionary<LanguageCode, string>());

        Assert.Equal(SharedKernelErrorCodes.LocalizedText.Empty, result.Error.Code);
    }

    [Fact]
    public void Create_IgnoresBlankValues_AndTrims()
    {
        var result = LocalizedText.Create(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Arabic] = "  فندق  ",
            [LanguageCode.English] = "   ",
        });

        Assert.True(result.IsSuccess);
        Assert.Equal("فندق", result.Value.Get(LanguageCode.Arabic));
        Assert.False(result.Value.Has(LanguageCode.English));
    }

    [Fact]
    public void Create_WithUndefinedLanguage_Fails()
    {
        var result = LocalizedText.Create((LanguageCode)99, "x");

        Assert.Equal(SharedKernelErrorCodes.LocalizedText.UnsupportedLanguage, result.Error.Code);
    }

    [Fact]
    public void Get_FallsBackToFallbackLanguage_ThenAnyLanguage()
    {
        var text = LocalizedText.Create(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.English] = "Hotel",
        }).Value;

        Assert.Equal("Hotel", text.Get(LanguageCode.Russian));
        Assert.Equal("Hotel", text.Get(LanguageCode.Russian, fallback: LanguageCode.Arabic));
    }

    [Fact]
    public void Equality_DoesNotDependOnInsertionOrder()
    {
        var a = LocalizedText.Create(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Arabic] = "سوق",
            [LanguageCode.English] = "Market",
        }).Value;

        var b = LocalizedText.Create(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.English] = "Market",
            [LanguageCode.Arabic] = "سوق",
        }).Value;

        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("ar", LanguageCode.Arabic)]
    [InlineData("EN", LanguageCode.English)]
    [InlineData(" ru ", LanguageCode.Russian)]
    public void LanguageCode_ParsesIsoCodes(string iso, LanguageCode expected)
    {
        Assert.True(LanguageCodeExtensions.TryParseIsoCode(iso, out var language));
        Assert.Equal(expected, language);
        Assert.Equal(expected.ToIsoCode(), iso.Trim().ToLowerInvariant());
    }
}
