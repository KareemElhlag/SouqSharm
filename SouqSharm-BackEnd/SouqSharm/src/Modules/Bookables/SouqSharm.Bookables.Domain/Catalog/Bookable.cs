using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Domain.Catalog;

/// <summary>
/// An activity, a course or a service of one store. Shown to customers only when the team approved it and it is not
/// archived (the store must also be Active with the capability of its kind — checked by the caller). Any change the
/// customer sees (content, category, price, duration, place, details, photos) sends it back to Pending, like products.
/// The part that differs per kind is <see cref="Details"/> (typed, validated, stored as versioned jsonb).
/// </summary>
[Audited]
public sealed class Bookable : AggregateRoot<BookableId>
{
    public const int MaxMedia = 20;
    public const int MaxSearchTextLength = 2000;

    /// <summary>30 days, in minutes.</summary>
    public const int MaxDurationMinutes = 43_200;

    private readonly List<MediaItem> _media = [];

    private Bookable(
        BookableId id,
        Guid storeId,
        BookableKind kind,
        BookableCategoryId categoryId,
        BookableContent content,
        Money price,
        PriceUnit priceUnit,
        int? durationMinutes,
        DeliveryMode deliveryMode,
        BookableLocation? location,
        BookableDetails details,
        Guid createdBy,
        DateTimeOffset now)
        : base(id)
    {
        StoreId = storeId;
        Kind = kind;
        CategoryId = categoryId;
        Content = content;
        Price = price;
        PriceUnit = priceUnit;
        DurationMinutes = durationMinutes;
        DeliveryMode = deliveryMode;
        SetLocation(location);
        Details = details;
        SetDetails(details);
        CreatedBy = createdBy;
        CreatedAtUtc = now;
        Approval = Approval.Submit(now);
        SearchText = BuildSearchText();
    }

    /// <summary>Required by EF Core.</summary>
    private Bookable()
    {
        Content = null!;
        Price = null!;
        Approval = null!;
        Details = null!;
    }

    public Guid StoreId { get; private set; }

    public BookableKind Kind { get; private set; }

    public BookableCategoryId CategoryId { get; private set; }

    public BookableContent Content { get; private set; }

    /// <summary>Always in the store currency.</summary>
    public Money Price { get; private set; }

    public PriceUnit PriceUnit { get; private set; }

    public int? DurationMinutes { get; private set; }

    public DeliveryMode DeliveryMode { get; private set; }

    public decimal? Latitude { get; private set; }

    public decimal? Longitude { get; private set; }

    public string? AreaCode { get; private set; }

    public BookableDetails Details { get; private set; }

    /// <summary>The "v" of the stored details (lets a query count rows still on an old version).</summary>
    public int DetailsVersion { get; private set; }

    /// <summary>Courses: the last intake date ("starts from" filter). Null for other kinds.</summary>
    public DateOnly? LastIntakeOn { get; private set; }

    public Approval Approval { get; private set; }

    public bool IsArchived { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Lower-case names in every language: what catalog searches match against.</summary>
    public string SearchText { get; private set; } = string.Empty;

    public IReadOnlyList<MediaItem> Media => _media.AsReadOnly();

    public BookableLocation? Location =>
        Latitude is { } lat && Longitude is { } lng ? BookableLocation.Create(lat, lng, AreaCode).Value : null;

    /// <summary>Approved and not archived (the store state is checked by the caller).</summary>
    public bool IsVisible => Approval.IsApproved && !IsArchived;

    public static Result<Bookable> Create(
        Guid storeId,
        BookableKind kind,
        BookableCategoryId categoryId,
        BookableContent content,
        Money price,
        PriceUnit priceUnit,
        int? durationMinutes,
        DeliveryMode deliveryMode,
        BookableLocation? location,
        BookableDetails details,
        Guid createdBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(details);

        if (!Enum.IsDefined(kind))
        {
            return BookableErrors.KindInvalid;
        }

        var checkedTerms = CheckTerms(kind, price, priceUnit, durationMinutes, deliveryMode);
        if (checkedTerms.IsFailure)
        {
            return checkedTerms.Error;
        }

        var checkedDetails = CheckDetails(kind, content.SourceLanguage, details);
        if (checkedDetails.IsFailure)
        {
            return checkedDetails.Error;
        }

        var bookable = new Bookable(new BookableId(Guid.CreateVersion7(now)), storeId, kind, categoryId, content, price, priceUnit, durationMinutes, deliveryMode, location, details, createdBy, now);
        bookable.Raise(new BookableSubmittedForReview(bookable.Id, storeId, kind, now));
        return bookable;
    }

    // ---- Merchant (back to Pending) -------------------------------------------------------------------------------

    public Result Update(
        BookableCategoryId categoryId,
        BookableContent content,
        Money price,
        PriceUnit priceUnit,
        int? durationMinutes,
        DeliveryMode deliveryMode,
        BookableLocation? location,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(price);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (price.Currency != Price.Currency)
        {
            return BookableErrors.CurrencyMismatch(Price.Currency);
        }

        var checkedTerms = CheckTerms(Kind, price, priceUnit, durationMinutes, deliveryMode);
        if (checkedTerms.IsFailure)
        {
            return checkedTerms;
        }

        if (content.SourceLanguage != Content.SourceLanguage || Details.Texts().Any(t => !t.Has(content.SourceLanguage)))
        {
            return BookableErrors.SourceLanguageMissing;
        }

        if (categoryId == CategoryId && content == Content && price == Price && priceUnit == PriceUnit
            && durationMinutes == DurationMinutes && deliveryMode == DeliveryMode && location == Location)
        {
            return Result.Success();
        }

        CategoryId = categoryId;
        Content = content;
        Price = price;
        PriceUnit = priceUnit;
        DurationMinutes = durationMinutes;
        DeliveryMode = deliveryMode;
        SetLocation(location);
        SearchText = BuildSearchText();
        Resubmit(now);
        return Result.Success();
    }

    public Result ChangeDetails(BookableDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var checkedDetails = CheckDetails(Kind, Content.SourceLanguage, details);
        if (checkedDetails.IsFailure)
        {
            return checkedDetails;
        }

        if (DetailsJson.Write(details) == DetailsJson.Write(Details))
        {
            return Result.Success();
        }

        SetDetails(details);
        Resubmit(now);
        return Result.Success();
    }

    /// <summary>Adds a photo. A 360° panorama needs the store flag (passed in by the caller).</summary>
    public Result AddMedia(MediaItem item, bool storeAllows360Media, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(item);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (item.Kind == MediaKind.Panorama360 && !storeAllows360Media)
        {
            return BookableErrors.Panorama360NotAllowed;
        }

        if (_media.Count >= MaxMedia && _media.All(m => m.FileKey != item.FileKey))
        {
            return BookableErrors.TooManyMedia(MaxMedia);
        }

        _media.RemoveAll(m => m.FileKey == item.FileKey);
        _media.Add(item);
        Resubmit(now);
        return Result.Success();
    }

    public Result RemoveMedia(string fileKey, DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (_media.RemoveAll(m => m.FileKey == fileKey) == 0)
        {
            return BookableErrors.MediaNotFound;
        }

        Resubmit(now);
        return Result.Success();
    }

    /// <summary>The merchant's "delete": hidden for good, kept for past bookings.</summary>
    public Result Archive(DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        IsArchived = true;
        Raise(new BookableArchived(Id, now));
        return Result.Success();
    }

    /// <summary>Back from the archive: waits for the team again (same rule as products).</summary>
    public Result Unarchive(DateTimeOffset now)
    {
        if (!IsArchived)
        {
            return BookableErrors.NotArchived;
        }

        IsArchived = false;
        Resubmit(now);
        return Result.Success();
    }

    // ---- Team ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Approves the waiting version. <paramref name="final"/> is the merchant's content completed in every
    /// <paramref name="requiredLanguages"/>; <paramref name="finalDetails"/> the details with their texts completed (only
    /// texts may differ). Null details keep the current ones, which must then already be complete.
    /// </summary>
    public Result Approve(BookableContent final, BookableDetails? finalDetails, IReadOnlyCollection<LanguageCode> requiredLanguages, Guid reviewerId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(requiredLanguages);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var details = finalDetails ?? Details;
        if (details.Kind != Kind || DetailsJson.Shape(details) != DetailsJson.Shape(Details))
        {
            return BookableErrors.DetailsChanged;
        }

        if ((final.FirstMissingLanguage(requiredLanguages) ?? details.FirstMissingLanguage(requiredLanguages)) is { } missing)
        {
            return BookableErrors.TranslationMissing(missing);
        }

        // The team translates the merchant's texts; it cannot drop the description or a highlight by leaving it out.
        if ((Content.Description is not null && final.Description is null) || final.Highlights.Count != Content.Highlights.Count
            || final.SourceLanguage != Content.SourceLanguage)
        {
            return BookableErrors.TranslationMissing(requiredLanguages.Count > 0 ? requiredLanguages.First() : Content.SourceLanguage);
        }

        var decided = Approval.Approve(reviewerId, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        Approval = decided.Value;
        Content = final;
        SetDetails(details);
        SearchText = BuildSearchText();
        Raise(new BookableApproved(Id, reviewerId, now));
        return Result.Success();
    }

    public Result Reject(Guid reviewerId, string? reason, DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var decided = Approval.Reject(reviewerId, reason, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        Approval = decided.Value;
        Raise(new BookableRejected(Id, decided.Value.LastReview!.Reason!, reviewerId, now));
        return Result.Success();
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------------

    private static Result CheckTerms(BookableKind kind, Money price, PriceUnit priceUnit, int? durationMinutes, DeliveryMode deliveryMode)
    {
        if (price.Amount <= 0)
        {
            return BookableErrors.PriceInvalid;
        }

        if (!Enum.IsDefined(priceUnit) || !kind.Allows(priceUnit))
        {
            return BookableErrors.PriceUnitInvalid;
        }

        if (!Enum.IsDefined(deliveryMode) || !kind.Allows(deliveryMode))
        {
            return BookableErrors.DeliveryModeInvalid;
        }

        return durationMinutes is < 1 or > MaxDurationMinutes ? BookableErrors.DurationInvalid(MaxDurationMinutes) : Result.Success();
    }

    private static Result CheckDetails(BookableKind kind, LanguageCode sourceLanguage, BookableDetails details)
    {
        if (details.Kind != kind)
        {
            return BookableErrors.DetailsMalformed;
        }

        return details.Texts().Any(t => !t.Has(sourceLanguage)) ? BookableErrors.SourceLanguageMissing : Result.Success();
    }

    private void SetLocation(BookableLocation? location)
    {
        Latitude = location?.Latitude;
        Longitude = location?.Longitude;
        AreaCode = location?.AreaCode;
    }

    private void SetDetails(BookableDetails details)
    {
        Details = details;
        DetailsVersion = BookableDetails.CurrentVersion;
        LastIntakeOn = (details as CourseDetails)?.LastIntakeOn;
    }

    private string BuildSearchText()
    {
        var text = string.Join(' ', Content.Name.Values.Values).ToLowerInvariant();
        return text.Length > MaxSearchTextLength ? text[..MaxSearchTextLength] : text;
    }

    private Result EnsureEditable() => IsArchived ? BookableErrors.Archived : Result.Success();

    private void Resubmit(DateTimeOffset now)
    {
        Approval = Approval.Submit(now);
        Raise(new BookableSubmittedForReview(Id, StoreId, Kind, now));
    }
}

public sealed record BookableSubmittedForReview(BookableId BookableId, Guid StoreId, BookableKind Kind, DateTimeOffset At) : DomainEvent(At);

public sealed record BookableApproved(BookableId BookableId, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record BookableRejected(BookableId BookableId, string Reason, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record BookableArchived(BookableId BookableId, DateTimeOffset At) : DomainEvent(At);
