namespace SouqSharm.Bookables.Domain.Errors;

/// <summary>The only place in code where these error keys are written (catalog: Bookables.errors.json).</summary>
public static class BookablesErrorCodes
{
    public static class Bookable
    {
        public const string NotFound = "BKB.Bookable.NotFound";
        public const string Archived = "BKB.Bookable.Archived";
        public const string NotArchived = "BKB.Bookable.NotArchived";
        public const string StaleVersion = "BKB.Bookable.StaleVersion";
        public const string KindInvalid = "BKB.Bookable.KindInvalid";
        public const string NameInvalid = "BKB.Bookable.NameInvalid";
        public const string DescriptionTooLong = "BKB.Bookable.DescriptionTooLong";
        public const string HighlightInvalid = "BKB.Bookable.HighlightInvalid";
        public const string SourceLanguageMissing = "BKB.Bookable.SourceLanguageMissing";
        public const string TranslationMissing = "BKB.Bookable.TranslationMissing";
        public const string LanguageUnsupported = "BKB.Bookable.LanguageUnsupported";
        public const string PriceInvalid = "BKB.Bookable.PriceInvalid";
        public const string CurrencyMismatch = "BKB.Bookable.CurrencyMismatch";
        public const string PriceUnitInvalid = "BKB.Bookable.PriceUnitInvalid";
        public const string DeliveryModeInvalid = "BKB.Bookable.DeliveryModeInvalid";
        public const string DurationInvalid = "BKB.Bookable.DurationInvalid";
        public const string LocationInvalid = "BKB.Bookable.LocationInvalid";
    }

    public static class Details
    {
        public const string Malformed = "BKB.Details.Malformed";
        public const string VersionUnsupported = "BKB.Details.VersionUnsupported";
        public const string FieldInvalid = "BKB.Details.FieldInvalid";
        public const string Changed = "BKB.Details.Changed";
    }

    public static class Media
    {
        public const string TooMany = "BKB.Media.TooMany";
        public const string NotFound = "BKB.Media.NotFound";
        public const string Panorama360NotAllowed = "BKB.Media.Panorama360NotAllowed";
    }

    public static class Category
    {
        public const string NotFound = "BKB.Category.NotFound";
        public const string SlugInvalid = "BKB.Category.SlugInvalid";
        public const string Inactive = "BKB.Category.Inactive";
        public const string KindMismatch = "BKB.Category.KindMismatch";
    }

    public static class Capability
    {
        public const string NotAllowed = "BKB.Capability.NotAllowed";
    }

    public static class Store
    {
        public const string NotLinked = "BKB.Store.NotLinked";
    }

    public static class Booking
    {
        public const string NotFound = "BKB.Booking.NotFound";
        public const string KeyRequired = "BKB.Booking.KeyRequired";
        public const string NotCustomer = "BKB.Booking.NotCustomer";
        public const string CustomerInactive = "BKB.Booking.CustomerInactive";
        public const string NotBookable = "BKB.Booking.NotBookable";
        public const string PeopleInvalid = "BKB.Booking.PeopleInvalid";
        public const string DateInvalid = "BKB.Booking.DateInvalid";
        public const string IntakeUnknown = "BKB.Booking.IntakeUnknown";
        public const string OptionUnknown = "BKB.Booking.OptionUnknown";
        public const string NotesTooLong = "BKB.Booking.NotesTooLong";
        public const string InvalidTransition = "BKB.Booking.InvalidTransition";
        public const string ReasonRequired = "BKB.Booking.ReasonRequired";
    }
}
