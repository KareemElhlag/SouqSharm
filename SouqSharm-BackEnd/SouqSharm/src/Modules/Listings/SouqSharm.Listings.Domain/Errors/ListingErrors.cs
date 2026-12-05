using System.Globalization;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Errors;

/// <summary>Every Listings domain error, built from <see cref="ListingsErrorCodes"/>.</summary>
public static class ListingErrors
{
    public static readonly Error ProductNotFound = new(ListingsErrorCodes.Product.NotFound);
    public static readonly Error Archived = new(ListingsErrorCodes.Product.Archived);
    public static readonly Error NotArchived = new(ListingsErrorCodes.Product.NotArchived);
    public static readonly Error StaleVersion = new(ListingsErrorCodes.Product.StaleVersion);
    public static readonly Error SourceLanguageMissing = new(ListingsErrorCodes.Product.SourceLanguageMissing);
    public static readonly Error PriceInvalid = new(ListingsErrorCodes.Product.PriceInvalid);
    public static readonly Error LanguageUnsupported = new(ListingsErrorCodes.Product.LanguageUnsupported);
    public static readonly Error BarcodeInvalid = new(ListingsErrorCodes.Barcode.Invalid);
    public static readonly Error VariantDuplicate = new(ListingsErrorCodes.Variant.Duplicate);
    public static readonly Error VariantNotFound = new(ListingsErrorCodes.Variant.NotFound);
    public static readonly Error VariantRequired = new(ListingsErrorCodes.Variant.Required);
    public static readonly Error VariantNotExpected = new(ListingsErrorCodes.Variant.NotExpected);
    public static readonly Error VariantHasStock = new(ListingsErrorCodes.Variant.HasStock);
    public static readonly Error BaseStockNotEmpty = new(ListingsErrorCodes.Variant.BaseStockNotEmpty);
    public static readonly Error ExtraPriceInvalid = new(ListingsErrorCodes.Extra.PriceInvalid);
    public static readonly Error ExtraNotFound = new(ListingsErrorCodes.Extra.NotFound);
    public static readonly Error StockQuantityInvalid = new(ListingsErrorCodes.Stock.QuantityInvalid);
    public static readonly Error StockNoLines = new(ListingsErrorCodes.Stock.NoLines);
    public static readonly Error Panorama360NotAllowed = new(ListingsErrorCodes.Media.Panorama360NotAllowed);
    public static readonly Error MediaNotFound = new(ListingsErrorCodes.Media.NotFound);
    public static readonly Error CategoryNotFound = new(ListingsErrorCodes.Category.NotFound);
    public static readonly Error CategorySlugInvalid = new(ListingsErrorCodes.Category.SlugInvalid);
    public static readonly Error CategoryInactive = new(ListingsErrorCodes.Category.Inactive);
    public static readonly Error CapabilityNotAllowed = new(ListingsErrorCodes.Capability.NotAllowed);
    public static readonly Error StoreNotLinked = new(ListingsErrorCodes.Store.NotLinked);
    public static readonly Error OfferNotFound = new(ListingsErrorCodes.Offer.NotFound);
    public static readonly Error OfferValueInvalid = new(ListingsErrorCodes.Offer.ValueInvalid);
    public static readonly Error OfferPeriodInvalid = new(ListingsErrorCodes.Offer.PeriodInvalid);
    public static readonly Error OfferOverlaps = new(ListingsErrorCodes.Offer.Overlaps);
    public static readonly Error OfferClosed = new(ListingsErrorCodes.Offer.Closed);
    public static readonly Error OfferStaleVersion = new(ListingsErrorCodes.Offer.StaleVersion);

    public static Error OfferFixedTooHigh(Money price) => new(ListingsErrorCodes.Offer.FixedTooHigh, ("price", price.ToString()));

    public static Error NameInvalid(int max) => new(ListingsErrorCodes.Product.NameInvalid, ("max", Text(max)));

    public static Error DescriptionTooLong(int max) => new(ListingsErrorCodes.Product.DescriptionTooLong, ("max", Text(max)));

    public static Error TranslationMissing(LanguageCode language) =>
        new(ListingsErrorCodes.Product.TranslationMissing, ("language", language.ToIsoCode()));

    public static Error FeatureInvalid(int max, int count) =>
        new(ListingsErrorCodes.Product.FeatureInvalid, ("max", Text(max)), ("count", Text(count)));

    public static Error CurrencyMismatch(Currency expected) =>
        new(ListingsErrorCodes.Product.CurrencyMismatch, ("currency", expected.Code));

    public static Error SkuInvalid(int max) => new(ListingsErrorCodes.Sku.Invalid, ("max", Text(max)));

    public static Error SkuDuplicate(string sku) => new(ListingsErrorCodes.Sku.Duplicate, ("sku", sku));

    public static Error VariantOptionRequired(int max) => new(ListingsErrorCodes.Variant.OptionRequired, ("max", Text(max)));

    public static Error TooManyVariants(int max) => new(ListingsErrorCodes.Variant.TooMany, ("max", Text(max)));

    public static Error ExtraNameInvalid(int max) => new(ListingsErrorCodes.Extra.NameInvalid, ("max", Text(max)));

    public static Error TooManyExtras(int max) => new(ListingsErrorCodes.Extra.TooMany, ("max", Text(max)));

    public static Error StockInsufficient(int available) => new(ListingsErrorCodes.Stock.Insufficient, ("available", Text(available)));

    public static Error StockLineUnknown(int line) => new(ListingsErrorCodes.Stock.LineUnknown, ("line", Text(line)));

    public static Error StockFileInvalid(int line) => new(ListingsErrorCodes.Stock.FileInvalid, ("line", Text(line)));

    public static Error TooManyMedia(int max) => new(ListingsErrorCodes.Media.TooMany, ("max", Text(max)));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
