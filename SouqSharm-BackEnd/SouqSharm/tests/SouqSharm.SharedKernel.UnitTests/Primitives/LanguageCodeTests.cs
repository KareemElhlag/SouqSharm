using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.UnitTests.Primitives;

public sealed class LanguageCodeTests
{
    [Theory]
    [InlineData("ar", "ar")]
    [InlineData(" EN ", "en")]
    [InlineData("fil", "fil")]
    public void TryParse_AcceptsTwoOrThreeLetters(string input, string expected)
    {
        Assert.True(LanguageCode.TryParse(input, out var language));
        Assert.Equal(expected, language.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("arab")]
    [InlineData("a1")]
    [InlineData("ar-EG")]
    public void TryParse_RefusesAnythingElse(string? input)
    {
        Assert.False(LanguageCode.TryParse(input, out _));
    }

    [Fact]
    public void OnlyArabicIsRightToLeft_AmongTheDefaults()
    {
        Assert.True(LanguageCode.Arabic.IsRightToLeft);
        Assert.False(LanguageCode.English.IsRightToLeft);
        Assert.False(LanguageCode.Russian.IsRightToLeft);
    }

    [Fact]
    public void Default_IsArabicEnglishRussian()
    {
        Assert.Equal([LanguageCode.Arabic, LanguageCode.English, LanguageCode.Russian], SupportedLanguages.Default.All);
    }

    [Fact]
    public void From_SkipsBadCodes_AndDuplicates()
    {
        var languages = SupportedLanguages.From(["ar", "EN", "de", "xx-1", null, "ar"]);

        Assert.Equal(["ar", "en", "de"], languages.All.Select(l => l.Code));
        Assert.True(languages.IsSupported(LanguageCode.English));
        Assert.False(languages.IsSupported(LanguageCode.Russian));
    }

    [Fact]
    public void From_NothingUsable_FallsBackToTheDefaults()
    {
        Assert.Equal(SupportedLanguages.Default.All, SupportedLanguages.From(["???"]).All);
        Assert.Equal(SupportedLanguages.Default.All, SupportedLanguages.From(null).All);
    }
}
