using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Domain.Catalog;

/// <summary>
/// What the customer reads: name, description and short highlights. The merchant writes them in one language
/// (<see cref="SourceLanguage"/>); the team completes the other languages when it approves (same rule as products).
/// </summary>
public sealed class BookableContent : ValueObject
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 5000;
    public const int MaxHighlights = 20;
    public const int MaxHighlightLength = 200;

    private BookableContent(LanguageCode sourceLanguage, LocalizedText name, LocalizedText? description, IReadOnlyList<LocalizedText> highlights)
    {
        SourceLanguage = sourceLanguage;
        Name = name;
        Description = description;
        Highlights = highlights;
    }

    public LanguageCode SourceLanguage { get; }

    public LocalizedText Name { get; }

    public LocalizedText? Description { get; }

    public IReadOnlyList<LocalizedText> Highlights { get; }

    public static Result<BookableContent> Create(LanguageCode sourceLanguage, LocalizedText name, LocalizedText? description, IReadOnlyList<LocalizedText>? highlights)
    {
        ArgumentNullException.ThrowIfNull(name);
        var list = highlights?.ToList() ?? [];

        if (!name.Has(sourceLanguage) || (description is not null && !description.Has(sourceLanguage)) || list.Any(h => !h.Has(sourceLanguage)))
        {
            return BookableErrors.SourceLanguageMissing;
        }

        if (name.Values.Values.Any(v => v.Length > MaxNameLength))
        {
            return BookableErrors.NameInvalid(MaxNameLength);
        }

        if (description is not null && description.Values.Values.Any(v => v.Length > MaxDescriptionLength))
        {
            return BookableErrors.DescriptionTooLong(MaxDescriptionLength);
        }

        if (list.Count > MaxHighlights || list.Any(h => h.Values.Values.Any(v => v.Length > MaxHighlightLength)))
        {
            return BookableErrors.HighlightInvalid(MaxHighlightLength, MaxHighlights);
        }

        return new BookableContent(sourceLanguage, name, description, list);
    }

    public LanguageCode? FirstMissingLanguage(IEnumerable<LanguageCode> required) =>
        Translations.FirstMissing(required, new LocalizedText?[] { Name, Description }.Concat(Highlights));

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return SourceLanguage;
        yield return Name;
        yield return Description;
        foreach (var highlight in Highlights)
        {
            yield return highlight;
        }
    }
}

/// <summary>Where it takes place (meeting point, school, service base): coordinates and an optional area code.</summary>
public sealed class BookableLocation : ValueObject
{
    public const int MaxAreaCodeLength = 50;

    private BookableLocation(decimal latitude, decimal longitude, string? areaCode)
    {
        Latitude = latitude;
        Longitude = longitude;
        AreaCode = areaCode;
    }

    public decimal Latitude { get; }

    public decimal Longitude { get; }

    /// <summary>Lower-case slug ("sharm-naama"), used to filter by area.</summary>
    public string? AreaCode { get; }

    public static Result<BookableLocation> Create(decimal latitude, decimal longitude, string? areaCode)
    {
        var area = string.IsNullOrWhiteSpace(areaCode) ? null : areaCode.Trim().ToLowerInvariant();
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180
            || (area is not null && (area.Length > MaxAreaCodeLength || !Slugs.IsValid(area))))
        {
            return BookableErrors.LocationInvalid;
        }

        return new BookableLocation(decimal.Round(latitude, 6), decimal.Round(longitude, 6), area);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Latitude;
        yield return Longitude;
        yield return AreaCode;
    }
}

/// <summary>Lower-case letters, digits and dashes, not starting or ending with a dash.</summary>
public static class Slugs
{
    public static bool IsValid(string? slug) =>
        !string.IsNullOrEmpty(slug)
        && slug.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
        && !slug.StartsWith('-') && !slug.EndsWith('-');
}
