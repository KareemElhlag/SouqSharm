using System.Globalization;
using System.Linq.Expressions;
using FluentValidation;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Application.Categories;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.Application.Validation;

// Request shape only, mirroring what the handlers/domain already refuse, with the same catalog codes.
// Existence, ownership, approval state, schedule/capacity and the per-kind details JSON stay in the handlers/domain.

public sealed class RequestBookingCommandValidator : AbstractValidator<RequestBookingCommand>
{
    public RequestBookingCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotNull().WithErrorCode(BookablesErrorCodes.Booking.KeyRequired).Length(1, BookingRequest.MaxKeyLength).WithErrorCode(BookablesErrorCodes.Booking.KeyRequired);
        RuleFor(x => x.Date).NotNull().WithErrorCode(BookablesErrorCodes.Booking.DateInvalid);
        RuleFor(x => x.Time)
            .Must(time => string.IsNullOrWhiteSpace(time)
                || TimeOnly.TryParseExact(time.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .WithErrorCode(BookablesErrorCodes.Booking.DateInvalid);
        RuleFor(x => x.People).InclusiveBetween(1, BookingRequest.MaxPeople).WithErrorCode(BookablesErrorCodes.Booking.PeopleInvalid);
        RuleFor(x => x.Notes).MaximumLength(BookingRequest.MaxNotesLength).WithErrorCode(BookablesErrorCodes.Booking.NotesTooLong);
    }
}

public sealed class CancelMyBookingCommandValidator : AbstractValidator<CancelMyBookingCommand>
{
    public CancelMyBookingCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(BookablesErrorCodes.Booking.ReasonRequired).Length(1, BookingRequest.MaxNotesLength).WithErrorCode(BookablesErrorCodes.Booking.ReasonRequired);
}

public sealed class ChangeBookingStatusCommandValidator : AbstractValidator<ChangeBookingStatusCommand>
{
    public ChangeBookingStatusCommandValidator()
    {
        RuleFor(x => x.Status)
            .Must(status => Enum.TryParse<BookingStatus>(status, ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed)
                && parsed != BookingStatus.Requested)
            .WithErrorCode(BookablesErrorCodes.Booking.InvalidTransition)
            .WithState((_, status) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["from"] = "?",
                ["to"] = status ?? string.Empty,
            });
        RuleFor(x => x.Note).MaximumLength(BookingRequest.MaxNotesLength).WithErrorCode(BookablesErrorCodes.Booking.ReasonRequired);
        RuleFor(x => x.Note)
            .Must((command, note) => !string.Equals(command.Status?.Trim(), nameof(BookingStatus.Cancelled), StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(note))
            .WithErrorCode(BookablesErrorCodes.Booking.ReasonRequired)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = BookingRequest.MaxNotesLength.ToString(CultureInfo.InvariantCulture),
            });
    }
}

public sealed class CreateBookableCommandValidator : AbstractValidator<CreateBookableCommand>
{
    public CreateBookableCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        BookableInputRules.Kind(this, x => x.Kind);
        BookableInputRules.Language(this, x => x.SourceLanguage, languages);
        BookableInputRules.Terms(this, x => x.Kind, x => x.Name, x => x.Description, x => x.Highlights,
            x => x.Price, x => x.PriceUnit, x => x.DurationMinutes, x => x.DeliveryMode,
            x => x.Latitude, x => x.Longitude, x => x.AreaCode);
    }
}

public sealed class UpdateBookableCommandValidator : AbstractValidator<UpdateBookableCommand>
{
    public UpdateBookableCommandValidator()
    {
        BookableInputRules.Kind(this, x => x.Kind);
        BookableInputRules.Terms(this, x => x.Kind, x => x.Name, x => x.Description, x => x.Highlights,
            x => x.Price, x => x.PriceUnit, x => x.DurationMinutes, x => x.DeliveryMode,
            x => x.Latitude, x => x.Longitude, x => x.AreaCode);
    }
}

public sealed class ChangeBookableDetailsCommandValidator : AbstractValidator<ChangeBookableDetailsCommand>
{
    public ChangeBookableDetailsCommandValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class AddBookableMediaCommandValidator : AbstractValidator<AddBookableMediaCommand>
{
    public AddBookableMediaCommandValidator()
    {
        BookableInputRules.Kind(this, x => x.Kind);
        RuleFor(x => x.FileKey).NotNull().WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid).Length(1, MediaItem.MaxKeyLength).WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class RemoveBookableMediaCommandValidator : AbstractValidator<RemoveBookableMediaCommand>
{
    public RemoveBookableMediaCommandValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class ArchiveBookableCommandValidator : AbstractValidator<ArchiveBookableCommand>
{
    public ArchiveBookableCommandValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class UnarchiveBookableCommandValidator : AbstractValidator<UnarchiveBookableCommand>
{
    public UnarchiveBookableCommandValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class GetMyBookableQueryValidator : AbstractValidator<GetMyBookableQuery>
{
    public GetMyBookableQueryValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class ListMyBookablesQueryValidator : AbstractValidator<ListMyBookablesQuery>
{
    public ListMyBookablesQueryValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class ListPendingBookablesQueryValidator : AbstractValidator<ListPendingBookablesQuery>
{
    public ListPendingBookablesQueryValidator() => BookableInputRules.OptionalKind(this, x => x.Kind);
}

public sealed class ListAllBookablesQueryValidator : AbstractValidator<ListAllBookablesQuery>
{
    public ListAllBookablesQueryValidator()
    {
        BookableInputRules.OptionalKind(this, x => x.Kind);
        RuleFor(x => x.State)
            .Must(state => string.IsNullOrWhiteSpace(state)
                || string.Equals(state.Trim(), "Archived", StringComparison.OrdinalIgnoreCase)
                || (Enum.TryParse<ApprovalState>(state.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)))
            .WithErrorCode(SharedKernelErrorCodes.Validation.Invalid);
    }
}

public sealed class ApproveBookableCommandValidator : AbstractValidator<ApproveBookableCommand>
{
    public ApproveBookableCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        BookableInputRules.Names(this, x => x.Names, languages, BookableContent.MaxNameLength, BookablesErrorCodes.Bookable.NameInvalid);
        BookableInputRules.Descriptions(this, x => x.Descriptions, languages, BookableContent.MaxDescriptionLength, BookablesErrorCodes.Bookable.DescriptionTooLong);
        RuleFor(x => x.Highlights)
            .Must(highlights => highlights is null
                || (highlights.Count <= BookableContent.MaxHighlights
                    && highlights.All(highlight => highlight is not null
                        && highlight.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed))
                        && highlight.Values.All(value => value is null || value.Length <= BookableContent.MaxHighlightLength))))
            .WithErrorCode(BookablesErrorCodes.Bookable.HighlightInvalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = BookableContent.MaxHighlightLength.ToString(CultureInfo.InvariantCulture),
                ["count"] = BookableContent.MaxHighlights.ToString(CultureInfo.InvariantCulture),
            });
    }
}

public sealed class RejectBookableCommandValidator : AbstractValidator<RejectBookableCommand>
{
    public RejectBookableCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired).Length(1, ApprovalReview.MaxReasonLength).WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired);
}

public sealed class BrowseBookablesQueryValidator : AbstractValidator<BrowseBookablesQuery>
{
    public BrowseBookablesQueryValidator()
    {
        BookableInputRules.Kind(this, x => x.Kind);
        RuleFor(x => x.DeliveryMode)
            .Must(mode => string.IsNullOrWhiteSpace(mode) || BookableInputRules.TryParseDeliveryMode(mode, out _))
            .WithErrorCode(BookablesErrorCodes.Bookable.DeliveryModeInvalid);
    }
}

public sealed class GetPublicBookableQueryValidator : AbstractValidator<GetPublicBookableQuery>
{
    public GetPublicBookableQueryValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

public sealed class CreateBookableCategoryCommandValidator : AbstractValidator<CreateBookableCategoryCommand>
{
    public CreateBookableCategoryCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        BookableInputRules.Kind(this, x => x.Kind);
        RuleFor(x => x.Slug).Must(BookableInputRules.IsValidSlug).WithErrorCode(BookablesErrorCodes.Category.SlugInvalid);
        BookableInputRules.Names(this, x => x.Names, languages, maxValueLength: null, tooLongCode: null);
    }
}

public sealed class UpdateBookableCategoryCommandValidator : AbstractValidator<UpdateBookableCategoryCommand>
{
    public UpdateBookableCategoryCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        BookableInputRules.Names(this, x => x.Names, languages, maxValueLength: null, tooLongCode: null);
    }
}

public sealed class ListBookableCategoriesQueryValidator : AbstractValidator<ListBookableCategoriesQuery>
{
    public ListBookableCategoriesQueryValidator() => BookableInputRules.Kind(this, x => x.Kind);
}

internal static class BookableInputRules
{
    public static bool IsValidSlug(string? slug)
    {
        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalized.Length is >= BookableCategory.MinSlugLength and <= BookableCategory.MaxSlugLength
            && Slugs.IsValid(normalized);
    }

    public static bool TryParsePriceUnit(string? value, out PriceUnit unit) =>
        Enum.TryParse(value?.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out unit) && Enum.IsDefined(unit);

    public static bool TryParseDeliveryMode(string? value, out DeliveryMode mode) =>
        Enum.TryParse(value?.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out mode) && Enum.IsDefined(mode);

    public static void Kind<TMessage>(AbstractValidator<TMessage> validator, Expression<Func<TMessage, string>> property) =>
        validator.RuleFor(property)
            .Must(kind => BookableRules.Parse(kind) is not null)
            .WithErrorCode(BookablesErrorCodes.Bookable.KindInvalid);

    public static void OptionalKind<TMessage>(AbstractValidator<TMessage> validator, Expression<Func<TMessage, string?>> property) =>
        validator.RuleFor(property)
            .Must(kind => string.IsNullOrWhiteSpace(kind) || BookableRules.Parse(kind) is not null)
            .WithErrorCode(BookablesErrorCodes.Bookable.KindInvalid);

    public static void Language<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string?>> property,
        ISupportedLanguages languages) =>
        validator.RuleFor(property)
            .Must(language => LanguageCode.TryParse(language, out var parsed) && languages.IsSupported(parsed))
            .WithErrorCode(BookablesErrorCodes.Bookable.LanguageUnsupported);

    public static void Terms<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string>> kind,
        Expression<Func<TMessage, string>> name,
        Expression<Func<TMessage, string?>> description,
        Expression<Func<TMessage, IReadOnlyList<string>?>> highlights,
        Expression<Func<TMessage, decimal>> price,
        Expression<Func<TMessage, string>> priceUnit,
        Expression<Func<TMessage, int?>> durationMinutes,
        Expression<Func<TMessage, string>> deliveryMode,
        Expression<Func<TMessage, decimal?>> latitude,
        Expression<Func<TMessage, decimal?>> longitude,
        Expression<Func<TMessage, string?>> areaCode)
    {
        var kindOf = kind.Compile();
        validator.RuleFor(name).NotNull().WithErrorCode(BookablesErrorCodes.Bookable.NameInvalid).Length(1, BookableContent.MaxNameLength).WithErrorCode(BookablesErrorCodes.Bookable.NameInvalid);
        validator.RuleFor(description).MaximumLength(BookableContent.MaxDescriptionLength).WithErrorCode(BookablesErrorCodes.Bookable.DescriptionTooLong);
        validator.RuleFor(highlights)
            .Must(list => list is null
                || (list.Count(highlight => !string.IsNullOrWhiteSpace(highlight)) <= BookableContent.MaxHighlights
                    && list.All(highlight => highlight is null || highlight.Trim().Length <= BookableContent.MaxHighlightLength)))
            .WithErrorCode(BookablesErrorCodes.Bookable.HighlightInvalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = BookableContent.MaxHighlightLength.ToString(CultureInfo.InvariantCulture),
                ["count"] = BookableContent.MaxHighlights.ToString(CultureInfo.InvariantCulture),
            });
        validator.RuleFor(price).GreaterThan(0m).WithErrorCode(BookablesErrorCodes.Bookable.PriceInvalid);
        validator.RuleFor(priceUnit)
            .Must((message, unit) => TryParsePriceUnit(unit, out var parsed)
                && (BookableRules.Parse(kindOf(message)) is not { } bookableKind || bookableKind.Allows(parsed)))
            .WithErrorCode(BookablesErrorCodes.Bookable.PriceUnitInvalid);
        validator.RuleFor(durationMinutes)
            .Must(duration => duration is null || duration is >= 1 and <= Bookable.MaxDurationMinutes)
            .WithErrorCode(BookablesErrorCodes.Bookable.DurationInvalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = Bookable.MaxDurationMinutes.ToString(CultureInfo.InvariantCulture),
            });
        validator.RuleFor(deliveryMode)
            .Must((message, mode) => TryParseDeliveryMode(mode, out var parsed)
                && (BookableRules.Parse(kindOf(message)) is not { } bookableKind || bookableKind.Allows(parsed)))
            .WithErrorCode(BookablesErrorCodes.Bookable.DeliveryModeInvalid);
        var latitudeOf = latitude.Compile();
        var longitudeOf = longitude.Compile();
        var areaCodeOf = areaCode.Compile();
        validator.RuleFor(latitude)
            .Must((message, lat) => IsValidLocation(lat, longitudeOf(message), areaCodeOf(message)))
            .WithErrorCode(BookablesErrorCodes.Bookable.LocationInvalid)
            .OverridePropertyName("location");
    }

    private static bool IsValidLocation(decimal? latitude, decimal? longitude, string? areaCode)
    {
        if (latitude is null && longitude is null)
        {
            return string.IsNullOrWhiteSpace(areaCode);
        }

        return latitude is { } lat && longitude is { } lon
            && BookableLocation.Create(lat, lon, areaCode).IsSuccess;
    }

    /// <summary>iso code → text: supported languages only, at least one real text, each within the cap when there is one.</summary>
    public static void Names<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, IReadOnlyDictionary<string, string>>> property,
        ISupportedLanguages languages,
        int? maxValueLength,
        string? tooLongCode)
    {
        validator.RuleFor(property)
            .Must(values => values is not null && values.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .WithErrorCode(SharedKernelErrorCodes.LocalizedText.Empty);
        validator.RuleFor(property)
            .Must(values => values is null || values.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed)))
            .WithErrorCode(BookablesErrorCodes.Bookable.LanguageUnsupported);
        if (maxValueLength is { } max && tooLongCode is not null)
        {
            validator.RuleFor(property)
                .Must(values => values is null || values.Values.All(value => value is null || value.Length <= max))
                .WithErrorCode(tooLongCode)
                .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["max"] = max.ToString(CultureInfo.InvariantCulture),
                });
        }
    }

    /// <summary>Optional iso code → text: absent or empty means none; a present map follows the same rules as names.</summary>
    public static void Descriptions<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, IReadOnlyDictionary<string, string>?>> property,
        ISupportedLanguages languages,
        int maxValueLength,
        string tooLongCode)
    {
        validator.RuleFor(property)
            .Must(values => values is not { Count: > 0 } || values.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .WithErrorCode(SharedKernelErrorCodes.LocalizedText.Empty);
        validator.RuleFor(property)
            .Must(values => values is null || values.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed)))
            .WithErrorCode(BookablesErrorCodes.Bookable.LanguageUnsupported);
        validator.RuleFor(property)
            .Must(values => values is null || values.Values.All(value => value is null || value.Length <= maxValueLength))
            .WithErrorCode(tooLongCode)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = maxValueLength.ToString(CultureInfo.InvariantCulture),
            });
    }
}
