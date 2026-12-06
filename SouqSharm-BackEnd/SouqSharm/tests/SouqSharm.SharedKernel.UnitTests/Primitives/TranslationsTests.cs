using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class TranslationsTests
{
    private static readonly Error Unsupported = new(SharedKernelErrorCodes.General.NullValue);

    [Fact]
    public void FromIso_ReadsOfferedLanguages()
    {
        var result = Translations.FromIso(new Dictionary<string, string> { ["ar"] = "غوص", ["en"] = "Diving" }, SupportedLanguages.Default, Unsupported, "names");

        Assert.True(result.IsSuccess);
        Assert.Equal("Diving", result.Value.Get(LanguageCode.English));
        Assert.Equal(new Dictionary<string, string> { ["ar"] = "غوص", ["en"] = "Diving" }, Translations.ToIso(result.Value));
    }

    [Fact]
    public void FromIso_ALanguageNotOffered_AnswersTheModuleError_OnTheField()
    {
        var onlyArabic = new SupportedLanguages([LanguageCode.Arabic]);

        var result = Translations.FromIso(new Dictionary<string, string> { ["en"] = "Diving" }, onlyArabic, Unsupported, "names");

        Assert.Equal((Unsupported.Code, "names"), (result.Error.Code, result.Error.Field));
    }

    [Fact]
    public void FirstMissing_LooksAtEveryText_AndSkipsNulls()
    {
        var both = LocalizedText.Create(new Dictionary<LanguageCode, string> { [LanguageCode.Arabic] = "أ", [LanguageCode.English] = "a" }).Value;
        var arabic = LocalizedText.Create(LanguageCode.Arabic, "ب").Value;

        Assert.Null(Translations.FirstMissing([LanguageCode.Arabic, LanguageCode.English], [both, null]));
        Assert.Equal(LanguageCode.English, Translations.FirstMissing([LanguageCode.Arabic, LanguageCode.English], [both, null, arabic]));
        Assert.Null(Translations.ToIso(null));
    }
}
