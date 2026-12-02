using SouqSharm.Listings.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Products;

/// <summary>
/// What the customer reads: name, description and a short list of features. The merchant writes them in one language
/// (<see cref="SourceLanguage"/>); the team completes the other languages when it approves.
/// </summary>
public sealed class ProductContent : ValueObject
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 5000;
    public const int MaxFeatures = 20;
    public const int MaxFeatureLength = 200;

    private ProductContent(LanguageCode sourceLanguage, LocalizedText name, LocalizedText? description, IReadOnlyList<LocalizedText> features)
    {
        SourceLanguage = sourceLanguage;
        Name = name;
        Description = description;
        Features = features;
    }

    public LanguageCode SourceLanguage { get; }

    public LocalizedText Name { get; }

    public LocalizedText? Description { get; }

    /// <summary>Short selling points ("100% cotton", "2-year warranty"), in display order.</summary>
    public IReadOnlyList<LocalizedText> Features { get; }

    public static Result<ProductContent> Create(
        LanguageCode sourceLanguage,
        LocalizedText name,
        LocalizedText? description,
        IReadOnlyList<LocalizedText>? features)
    {
        ArgumentNullException.ThrowIfNull(name);
        var list = features?.ToList() ?? [];

        if (!name.Has(sourceLanguage) || (description is not null && !description.Has(sourceLanguage))
            || list.Any(f => !f.Has(sourceLanguage)))
        {
            return ListingErrors.SourceLanguageMissing;
        }

        if (name.Values.Values.Any(v => v.Length > MaxNameLength))
        {
            return ListingErrors.NameInvalid(MaxNameLength);
        }

        if (description is not null && description.Values.Values.Any(v => v.Length > MaxDescriptionLength))
        {
            return ListingErrors.DescriptionTooLong(MaxDescriptionLength);
        }

        if (list.Count > MaxFeatures || list.Any(f => f.Values.Values.Any(v => v.Length > MaxFeatureLength)))
        {
            return ListingErrors.FeatureInvalid(MaxFeatureLength, MaxFeatures);
        }

        return new ProductContent(sourceLanguage, name, description, list);
    }

    /// <summary>The first of <paramref name="required"/> missing anywhere in the content (approval needs them all).</summary>
    public LanguageCode? FirstMissingLanguage(IEnumerable<LanguageCode> required) =>
        (required ?? throw new ArgumentNullException(nameof(required)))
            .Where(language => !Name.Has(language)
                || (Description is not null && !Description.Has(language))
                || Features.Any(f => !f.Has(language)))
            .Select(language => (LanguageCode?)language)
            .FirstOrDefault();

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return SourceLanguage;
        yield return Name;
        yield return Description;
        foreach (var feature in Features)
        {
            yield return feature;
        }
    }
}
