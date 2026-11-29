namespace SouqSharm.SharedKernel.Primitives;

/// <summary>Languages supported by SouqSharm content and UI.</summary>
public enum LanguageCode
{
    Arabic = 1,
    English = 2,
    Russian = 3,
}

public static class LanguageCodeExtensions
{
    /// <summary>ISO 639-1 code: "ar", "en", "ru".</summary>
    public static string ToIsoCode(this LanguageCode language) => language switch
    {
        LanguageCode.Arabic => "ar",
        LanguageCode.English => "en",
        LanguageCode.Russian => "ru",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported language."),
    };

    public static bool TryParseIsoCode(string? isoCode, out LanguageCode language)
    {
        switch (isoCode?.Trim().ToUpperInvariant())
        {
            case "AR":
                language = LanguageCode.Arabic;
                return true;
            case "EN":
                language = LanguageCode.English;
                return true;
            case "RU":
                language = LanguageCode.Russian;
                return true;
            default:
                language = default;
                return false;
        }
    }
}
