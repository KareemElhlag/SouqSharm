using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.UnitTests.Primitives;

public sealed class TextRulesTests
{
    [Theory]
    [InlineData("Mona")]
    [InlineData("منى حسن")]
    [InlineData("Мона")]
    [InlineData("Café & Co. — 24/7 🍕")]
    [InlineData("")]
    [InlineData(null)]
    public void NormalText_IsSafe(string? text) => Assert.False(TextRules.HasUnsafeCharacters(text));

    [Theory]
    [InlineData("abc\u202Edef")] // RLO
    [InlineData("abc\u2066def")] // LRI
    [InlineData("abc\u200Bdef")] // zero-width space
    [InlineData("abc\u200Fdef")] // RLM
    [InlineData("abc\ndef")]
    [InlineData("abc\u0007def")]
    [InlineData("abc\u2028def")]
    public void HiddenOrControlCharacters_AreUnsafe(string text) => Assert.True(TextRules.HasUnsafeCharacters(text));

    [Fact]
    public void LocalizedText_RejectsHiddenCharacters() =>
        Assert.Equal(
            SharedKernelErrorCodes.LocalizedText.InvalidCharacters,
            LocalizedText.Create(LanguageCode.English, "Shop\u202E").Error.Code);
}
