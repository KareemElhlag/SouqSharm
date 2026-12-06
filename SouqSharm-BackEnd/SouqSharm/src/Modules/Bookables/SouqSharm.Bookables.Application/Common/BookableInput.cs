using System.Text.Json;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.Application.Common;

/// <summary>Builds domain values from request values (route segment, iso codes, plain strings, amounts, JSON).</summary>
internal static class BookableInput
{
    /// <summary>"activities", "courses", "services" (or the singular).</summary>
    public static Result<BookableKind> Kind(string? segment) =>
        BookableRules.Parse(segment) is { } kind ? kind : BookableErrors.KindInvalid;

    /// <summary>The store capability each kind needs.</summary>
    public static PublishCapabilities Capability(BookableKind kind) => kind switch
    {
        BookableKind.Activity => PublishCapabilities.Activities,
        BookableKind.Course => PublishCapabilities.Courses,
        BookableKind.Service => PublishCapabilities.Services,
        _ => PublishCapabilities.None,
    };

    public static string Name(BookableKind kind) => kind.ToString().ToLowerInvariant();

    public static Result<LanguageCode> Language(string? iso, ISupportedLanguages languages) =>
        LanguageCode.TryParse(iso, out var language) && languages.IsSupported(language)
            ? language
            : BookableErrors.LanguageUnsupported.ForField("sourceLanguage");

    /// <summary>Merchant content: every text in the one source language.</summary>
    public static Result<BookableContent> Content(LanguageCode language, string? name, string? description, IReadOnlyList<string>? highlights)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return BookableErrors.NameInvalid(BookableContent.MaxNameLength).ForField("name");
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
        foreach (var highlight in (highlights ?? []).Where(h => !string.IsNullOrWhiteSpace(h)))
        {
            var created = LocalizedText.Create(language, highlight);
            if (created.IsFailure)
            {
                return created.Error.ForField("highlights");
            }

            list.Add(created.Value);
        }

        var content = BookableContent.Create(language, names.Value, descriptions, list);
        return content.IsFailure ? content.Error.ForField("name") : content;
    }

    /// <summary>Team content at approval: iso code → text for each field.</summary>
    public static Result<BookableContent> Translations(
        LanguageCode sourceLanguage,
        IReadOnlyDictionary<string, string>? names,
        IReadOnlyDictionary<string, string>? descriptions,
        IReadOnlyList<IReadOnlyDictionary<string, string>>? highlights,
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
        foreach (var highlight in highlights ?? [])
        {
            var created = Localized(highlight, "highlights", languages);
            if (created.IsFailure)
            {
                return created.Error;
            }

            list.Add(created.Value);
        }

        return BookableContent.Create(sourceLanguage, name.Value, description, list);
    }

    public static Result<LocalizedText> Localized(IReadOnlyDictionary<string, string>? values, string field, ISupportedLanguages languages) =>
        SouqSharm.SharedKernel.Primitives.Translations.FromIso(values, languages, BookableErrors.LanguageUnsupported, field);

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

    public static Result<PriceUnit> PriceUnit(string? value) =>
        Enum.TryParse<PriceUnit>(value?.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var unit) && Enum.IsDefined(unit)
            ? unit
            : BookableErrors.PriceUnitInvalid.ForField("priceUnit");

    public static Result<DeliveryMode> DeliveryMode(string? value) =>
        Enum.TryParse<DeliveryMode>(value?.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var mode) && Enum.IsDefined(mode)
            ? mode
            : BookableErrors.DeliveryModeInvalid.ForField("deliveryMode");

    /// <summary>Both coordinates or none.</summary>
    public static Result<BookableLocation?> Location(decimal? latitude, decimal? longitude, string? areaCode)
    {
        if (latitude is null && longitude is null)
        {
            return string.IsNullOrWhiteSpace(areaCode)
                ? Result.Success<BookableLocation?>(null)
                : Result.Failure<BookableLocation?>(BookableErrors.LocationInvalid.ForField("latitude"));
        }

        if (latitude is null || longitude is null)
        {
            return Result.Failure<BookableLocation?>(BookableErrors.LocationInvalid.ForField(latitude is null ? "latitude" : "longitude"));
        }

        var location = BookableLocation.Create(latitude.Value, longitude.Value, areaCode);
        return location.IsFailure ? Result.Failure<BookableLocation?>(location.Error.ForField("location")) : location.Value;
    }

    /// <summary>The kind's details; their texts may only use languages the platform offers.</summary>
    public static Result<BookableDetails> Details(BookableKind kind, string? json, ISupportedLanguages languages)
    {
        var details = DetailsJson.Read(kind, json);
        if (details.IsFailure)
        {
            return details.Error.ForField("details");
        }

        return details.Value.Texts().SelectMany(t => t.Values.Keys).All(languages.IsSupported)
            ? details
            : BookableErrors.LanguageUnsupported.ForField("details");
    }

    public static string Media(MediaKind kind) => kind == MediaKind.Panorama360 ? "panorama360" : "image";

    /// <summary>The stored details as a JSON value for responses.</summary>
    public static JsonElement DetailsJsonElement(BookableDetails details)
    {
        using var document = JsonDocument.Parse(DetailsJson.Write(details));
        return document.RootElement.Clone();
    }

    public static IReadOnlyDictionary<string, string>? ToIso(LocalizedText? text) => SouqSharm.SharedKernel.Primitives.Translations.ToIso(text);
}

/// <summary>
/// The merchant's store always comes from the account link, never from the request. An item of another store or of
/// another kind answers "not found" (no hint that it exists).
/// </summary>
internal static class MerchantScope
{
    public static async Task<Result<StoreInfo>> StoreAsync(IStoreDirectory stores, Guid merchantId, CancellationToken cancellationToken)
    {
        var store = await stores.GetByOwnerAsync(merchantId, cancellationToken).ConfigureAwait(false);
        return store is null ? BookableErrors.StoreNotLinked : store;
    }

    public static async Task<Result<(StoreInfo Store, Bookable Bookable)>> BookableAsync(
        IStoreDirectory stores,
        IBookableRepository bookables,
        Guid merchantId,
        string? kind,
        Guid bookableId,
        CancellationToken cancellationToken)
    {
        var parsed = BookableInput.Kind(kind);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var store = await StoreAsync(stores, merchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return store.Error;
        }

        var bookable = await bookables.GetByIdAsync(new BookableId(bookableId), cancellationToken).ConfigureAwait(false);
        if (bookable is null || bookable.StoreId != store.Value.StoreId || bookable.Kind != parsed.Value)
        {
            return BookableErrors.NotFound;
        }

        return (store.Value, bookable);
    }
}
