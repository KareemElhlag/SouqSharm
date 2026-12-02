namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// A language, by its ISO 639 code ("ar", "en", "ru", "de"…). Which languages the platform offers is data
/// (<see cref="ISupportedLanguages"/>, setting <c>Platform:Languages</c>), not code: adding one needs no code change.
/// <see cref="Arabic"/>, <see cref="English"/> and <see cref="Russian"/> are the built-in defaults; English is the fallback.
/// </summary>
public readonly record struct LanguageCode : IComparable<LanguageCode>
{
    private static readonly HashSet<string> RightToLeft = new(StringComparer.Ordinal) { "ar", "fa", "he", "ur" };

    private readonly string? _code;

    private LanguageCode(string code) => _code = code;

    public static LanguageCode Arabic { get; } = new("ar");

    public static LanguageCode English { get; } = new("en");

    public static LanguageCode Russian { get; } = new("ru");

    /// <summary>The built-in languages, used when the setting is missing.</summary>
    public static IReadOnlyList<LanguageCode> Defaults { get; } = [Arabic, English, Russian];

    /// <summary>Lower-case ISO 639 code. The default value of the struct reads as English.</summary>
    public string Code => _code ?? "en";

    /// <summary>Written right to left (Arabic, Persian, Hebrew, Urdu).</summary>
    public bool IsRightToLeft => RightToLeft.Contains(Code);

    /// <summary>Any well-formed ISO 639-1/-2 code (2 or 3 letters). Whether the platform offers it is a separate check.</summary>
    public static bool TryParse(string? code, out LanguageCode language)
    {
        var text = code?.Trim().ToLowerInvariant();
        if (text is { Length: 2 or 3 } && text.All(char.IsAsciiLetterLower))
        {
            language = new LanguageCode(text);
            return true;
        }

        language = default;
        return false;
    }

    public int CompareTo(LanguageCode other) => string.CompareOrdinal(Code, other.Code);

    public bool Equals(LanguageCode other) => string.Equals(Code, other.Code, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Code);

    public override string ToString() => Code;

    public static bool operator <(LanguageCode left, LanguageCode right) => left.CompareTo(right) < 0;

    public static bool operator >(LanguageCode left, LanguageCode right) => left.CompareTo(right) > 0;

    public static bool operator <=(LanguageCode left, LanguageCode right) => left.CompareTo(right) <= 0;

    public static bool operator >=(LanguageCode left, LanguageCode right) => left.CompareTo(right) >= 0;
}

public static class LanguageCodeExtensions
{
    /// <summary>ISO 639 code: "ar", "en", "ru"…</summary>
    public static string ToIsoCode(this LanguageCode language) => language.Code;

    /// <summary>Same as <see cref="LanguageCode.TryParse"/> (kept for the existing callers).</summary>
    public static bool TryParseIsoCode(string? isoCode, out LanguageCode language) => LanguageCode.TryParse(isoCode, out language);
}

/// <summary>The languages the platform offers right now (setting <c>Platform:Languages</c>; default ar, en, ru).</summary>
public interface ISupportedLanguages
{
    IReadOnlyList<LanguageCode> All { get; }

    bool IsSupported(LanguageCode language);
}

/// <summary>A fixed list of supported languages (from configuration in the host, or the defaults).</summary>
public sealed class SupportedLanguages : ISupportedLanguages
{
    public SupportedLanguages(IEnumerable<LanguageCode>? languages = null)
    {
        var list = (languages ?? []).Distinct().ToList();
        All = list.Count > 0 ? list : [.. LanguageCode.Defaults];
    }

    /// <summary>ar, en, ru.</summary>
    public static SupportedLanguages Default { get; } = new();

    public IReadOnlyList<LanguageCode> All { get; }

    public bool IsSupported(LanguageCode language) => All.Contains(language);

    /// <summary>Reads codes like "ar,en,ru" or a list; unknown or malformed entries are skipped.</summary>
    public static SupportedLanguages From(IEnumerable<string?>? codes) =>
        new((codes ?? []).Select(c => LanguageCode.TryParse(c, out var language) ? (LanguageCode?)language : null)
            .OfType<LanguageCode>());
}
