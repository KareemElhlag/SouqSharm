using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Common;

/// <summary>Builds domain values from request values (iso codes, plain strings, amounts).</summary>
internal static class ListingTexts
{
    /// <summary>A language the platform offers (settings).</summary>
    public static Result<LanguageCode> Language(string? iso, ISupportedLanguages languages) =>
        LanguageCode.TryParse(iso, out var language) && languages.IsSupported(language)
            ? language
            : ListingErrors.LanguageUnsupported.ForField("sourceLanguage");

    /// <summary>Merchant content: every text in the one source language.</summary>
    public static Result<ProductContent> Content(LanguageCode language, string? name, string? description, IReadOnlyList<string>? features)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ListingErrors.NameInvalid(ProductContent.MaxNameLength).ForField("name");
        }

        var names = LocalizedText.Create(language, name);
        if (names.IsFailure)
        {
            return names.Error.ForField("name");
        }

        LocalizedText? descriptions = null;
        if (!string.IsNullOrWhiteSpace(description))
        {
            var created = LocalizedText.Create(language, description);
            if (created.IsFailure)
            {
                return created.Error.ForField("description");
            }

            descriptions = created.Value;
        }

        var list = new List<LocalizedText>();
        foreach (var feature in (features ?? []).Where(f => !string.IsNullOrWhiteSpace(f)))
        {
            var created = LocalizedText.Create(language, feature);
            if (created.IsFailure)
            {
                return created.Error.ForField("features");
            }

            list.Add(created.Value);
        }

        var content = ProductContent.Create(language, names.Value, descriptions, list);
        return content.IsFailure ? content.Error.ForField("name") : content;
    }

    /// <summary>Team content at approval: iso code → text for each field, all languages expected.</summary>
    public static Result<ProductContent> Translations(
        LanguageCode sourceLanguage,
        IReadOnlyDictionary<string, string>? names,
        IReadOnlyDictionary<string, string>? descriptions,
        IReadOnlyList<IReadOnlyDictionary<string, string>>? features,
        ISupportedLanguages languages)
    {
        var name = Localized(names, "names", languages);
        if (name.IsFailure)
        {
            return name.Error;
        }

        LocalizedText? description = null;
        if (descriptions is { Count: > 0 })
        {
            var created = Localized(descriptions, "descriptions", languages);
            if (created.IsFailure)
            {
                return created.Error;
            }

            description = created.Value;
        }

        var list = new List<LocalizedText>();
        foreach (var feature in features ?? [])
        {
            var created = Localized(feature, "features", languages);
            if (created.IsFailure)
            {
                return created.Error;
            }

            list.Add(created.Value);
        }

        return ProductContent.Create(sourceLanguage, name.Value, description, list);
    }

    /// <summary>iso code → text. Languages the platform does not offer (settings) are refused.</summary>
    public static Result<LocalizedText> Localized(IReadOnlyDictionary<string, string>? values, string field, ISupportedLanguages languages)
    {
        var map = new Dictionary<LanguageCode, string>();
        foreach (var (iso, text) in values ?? new Dictionary<string, string>())
        {
            if (!LanguageCode.TryParse(iso, out var language) || !languages.IsSupported(language))
            {
                return ListingErrors.LanguageUnsupported.ForField(field);
            }

            map[language] = text;
        }

        var created = LocalizedText.Create(map);
        return created.IsFailure ? created.Error.ForField(field) : created;
    }

    /// <summary>An amount in the store currency.</summary>
    public static Result<Money> Price(decimal amount, StoreInfo store, string field)
    {
        var currency = Currency.FromCode(store.CurrencyCode);
        if (currency.IsFailure)
        {
            return currency.Error;
        }

        var money = Money.Create(amount, currency.Value);
        return money.IsFailure ? money.Error.ForField(field) : money;
    }

    public static Result<Barcode?> OptionalBarcode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success<Barcode?>(null);
        }

        var barcode = Barcode.Create(value);
        return barcode.IsFailure ? Result.Failure<Barcode?>(barcode.Error.ForField("barcode")) : barcode.Value;
    }

    public static Result<Sku?> OptionalSku(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success<Sku?>(null);
        }

        var sku = Sku.Create(value);
        return sku.IsFailure ? Result.Failure<Sku?>(sku.Error.ForField("sku")) : sku.Value;
    }

    public static IReadOnlyDictionary<string, string>? ToIso(LocalizedText? text) =>
        text?.Values.ToDictionary(pair => pair.Key.ToIsoCode(), pair => pair.Value);
}
