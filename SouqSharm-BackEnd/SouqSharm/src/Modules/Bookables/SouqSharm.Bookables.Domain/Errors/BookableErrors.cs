using System.Globalization;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Domain.Errors;

/// <summary>Every Bookables domain error, built from <see cref="BookablesErrorCodes"/>.</summary>
public static class BookableErrors
{
    public static readonly Error NotFound = new(BookablesErrorCodes.Bookable.NotFound);
    public static readonly Error Archived = new(BookablesErrorCodes.Bookable.Archived);
    public static readonly Error NotArchived = new(BookablesErrorCodes.Bookable.NotArchived);
    public static readonly Error StaleVersion = new(BookablesErrorCodes.Bookable.StaleVersion);
    public static readonly Error KindInvalid = new(BookablesErrorCodes.Bookable.KindInvalid);
    public static readonly Error SourceLanguageMissing = new(BookablesErrorCodes.Bookable.SourceLanguageMissing);
    public static readonly Error LanguageUnsupported = new(BookablesErrorCodes.Bookable.LanguageUnsupported);
    public static readonly Error PriceInvalid = new(BookablesErrorCodes.Bookable.PriceInvalid);
    public static readonly Error PriceUnitInvalid = new(BookablesErrorCodes.Bookable.PriceUnitInvalid);
    public static readonly Error DeliveryModeInvalid = new(BookablesErrorCodes.Bookable.DeliveryModeInvalid);
    public static readonly Error LocationInvalid = new(BookablesErrorCodes.Bookable.LocationInvalid);
    public static readonly Error DetailsMalformed = new(BookablesErrorCodes.Details.Malformed);
    public static readonly Error DetailsChanged = new(BookablesErrorCodes.Details.Changed);
    public static readonly Error MediaNotFound = new(BookablesErrorCodes.Media.NotFound);
    public static readonly Error Panorama360NotAllowed = new(BookablesErrorCodes.Media.Panorama360NotAllowed);
    public static readonly Error CategoryNotFound = new(BookablesErrorCodes.Category.NotFound);
    public static readonly Error CategorySlugInvalid = new(BookablesErrorCodes.Category.SlugInvalid);
    public static readonly Error CategoryInactive = new(BookablesErrorCodes.Category.Inactive);
    public static readonly Error CategoryKindMismatch = new(BookablesErrorCodes.Category.KindMismatch);
    public static readonly Error CapabilityNotAllowed = new(BookablesErrorCodes.Capability.NotAllowed);
    public static readonly Error StoreNotLinked = new(BookablesErrorCodes.Store.NotLinked);
    public static readonly Error BookingNotFound = new(BookablesErrorCodes.Booking.NotFound);
    public static readonly Error NotCustomer = new(BookablesErrorCodes.Booking.NotCustomer);
    public static readonly Error CustomerInactive = new(BookablesErrorCodes.Booking.CustomerInactive);
    public static readonly Error NotBookable = new(BookablesErrorCodes.Booking.NotBookable);
    public static readonly Error DateInvalid = new(BookablesErrorCodes.Booking.DateInvalid);
    public static readonly Error IntakeUnknown = new(BookablesErrorCodes.Booking.IntakeUnknown);

    public static Error NameInvalid(int max) => new(BookablesErrorCodes.Bookable.NameInvalid, ("max", Text(max)));

    public static Error DescriptionTooLong(int max) => new(BookablesErrorCodes.Bookable.DescriptionTooLong, ("max", Text(max)));

    public static Error HighlightInvalid(int max, int count) =>
        new(BookablesErrorCodes.Bookable.HighlightInvalid, ("max", Text(max)), ("count", Text(count)));

    public static Error TranslationMissing(LanguageCode language) =>
        new(BookablesErrorCodes.Bookable.TranslationMissing, ("language", language.ToIsoCode()));

    public static Error CurrencyMismatch(Currency expected) => new(BookablesErrorCodes.Bookable.CurrencyMismatch, ("currency", expected.Code));

    public static Error DurationInvalid(int max) => new(BookablesErrorCodes.Bookable.DurationInvalid, ("max", Text(max)));

    public static Error DetailsVersionUnsupported(int version) => new(BookablesErrorCodes.Details.VersionUnsupported, ("version", Text(version)));

    /// <summary>A details field by its JSON path ("capacity.maxPeople", "intakes[1].seats").</summary>
    public static Error DetailsField(string field) => new(BookablesErrorCodes.Details.FieldInvalid, ("field", field));

    public static Error TooManyMedia(int max) => new(BookablesErrorCodes.Media.TooMany, ("max", Text(max)));

    public static Error KeyRequired(int max) => new(BookablesErrorCodes.Booking.KeyRequired, ("max", Text(max)));

    public static Error PeopleInvalid(int max) => new(BookablesErrorCodes.Booking.PeopleInvalid, ("max", Text(max)));

    public static Error OptionUnknown(string option) => new(BookablesErrorCodes.Booking.OptionUnknown, ("option", option));

    public static Error NotesTooLong(int max) => new(BookablesErrorCodes.Booking.NotesTooLong, ("max", Text(max)));

    public static Error InvalidTransition(string from, string to) => new(BookablesErrorCodes.Booking.InvalidTransition, ("from", from), ("to", to));

    public static Error ReasonRequired(int max) => new(BookablesErrorCodes.Booking.ReasonRequired, ("max", Text(max)));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
