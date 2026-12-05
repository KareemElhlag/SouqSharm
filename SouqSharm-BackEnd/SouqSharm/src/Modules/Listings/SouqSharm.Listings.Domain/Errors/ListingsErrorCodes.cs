namespace SouqSharm.Listings.Domain.Errors;

/// <summary>The only place in code where these error keys are written (catalog: Listings.errors.json).</summary>
public static class ListingsErrorCodes
{
    public static class Product
    {
        public const string NotFound = "LST.Product.NotFound";
        public const string Archived = "LST.Product.Archived";
        public const string NotArchived = "LST.Product.NotArchived";
        public const string StaleVersion = "LST.Product.StaleVersion";
        public const string NameInvalid = "LST.Product.NameInvalid";
        public const string DescriptionTooLong = "LST.Product.DescriptionTooLong";
        public const string SourceLanguageMissing = "LST.Product.SourceLanguageMissing";
        public const string TranslationMissing = "LST.Product.TranslationMissing";
        public const string FeatureInvalid = "LST.Product.FeatureInvalid";
        public const string PriceInvalid = "LST.Product.PriceInvalid";
        public const string CurrencyMismatch = "LST.Product.CurrencyMismatch";
        public const string LanguageUnsupported = "LST.Product.LanguageUnsupported";
    }

    public static class Barcode
    {
        public const string Invalid = "LST.Barcode.Invalid";
    }

    public static class Sku
    {
        public const string Invalid = "LST.Sku.Invalid";
        public const string Duplicate = "LST.Sku.Duplicate";
    }

    public static class Variant
    {
        public const string OptionRequired = "LST.Variant.OptionRequired";
        public const string Duplicate = "LST.Variant.Duplicate";
        public const string NotFound = "LST.Variant.NotFound";
        public const string Required = "LST.Variant.Required";
        public const string NotExpected = "LST.Variant.NotExpected";
        public const string HasStock = "LST.Variant.HasStock";
        public const string BaseStockNotEmpty = "LST.Variant.BaseStockNotEmpty";
        public const string TooMany = "LST.Variant.TooMany";
    }

    public static class Extra
    {
        public const string NameInvalid = "LST.Extra.NameInvalid";
        public const string PriceInvalid = "LST.Extra.PriceInvalid";
        public const string NotFound = "LST.Extra.NotFound";
        public const string TooMany = "LST.Extra.TooMany";
    }

    public static class Stock
    {
        public const string Insufficient = "LST.Stock.Insufficient";
        public const string QuantityInvalid = "LST.Stock.QuantityInvalid";
        public const string NoLines = "LST.Stock.NoLines";
        public const string LineUnknown = "LST.Stock.LineUnknown";
        public const string FileInvalid = "LST.Stock.FileInvalid";
    }

    public static class Media
    {
        public const string Panorama360NotAllowed = "LST.Media.Panorama360NotAllowed";
        public const string TooMany = "LST.Media.TooMany";
        public const string NotFound = "LST.Media.NotFound";
    }

    public static class Category
    {
        public const string NotFound = "LST.Category.NotFound";
        public const string SlugInvalid = "LST.Category.SlugInvalid";
        public const string Inactive = "LST.Category.Inactive";
    }

    public static class Capability
    {
        public const string NotAllowed = "LST.Capability.NotAllowed";
    }

    public static class Store
    {
        public const string NotLinked = "LST.Store.NotLinked";
    }

    public static class Offer
    {
        public const string NotFound = "LST.Offer.NotFound";
        public const string ValueInvalid = "LST.Offer.ValueInvalid";
        public const string FixedTooHigh = "LST.Offer.FixedTooHigh";
        public const string PeriodInvalid = "LST.Offer.PeriodInvalid";
        public const string Overlaps = "LST.Offer.Overlaps";
        public const string Closed = "LST.Offer.Closed";
        public const string StaleVersion = "LST.Offer.StaleVersion";
    }
}
