using SouqSharm.Listings.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Products;

/// <summary>
/// A physical product sold by one store. Shown to customers only when the team approved it and it is not archived
/// (the store must also be Active with the Products capability — checked by the caller through the store directory).
/// Any change to what the customer sees (texts, price, category, codes, colors/sizes, extras, photos) sends it back to
/// Pending and hides it until approved again (decision 7). Stock changes do not (Q3): they go through
/// <see cref="ApplyStock"/>, the single entry point for manual, file, integration and order changes, and each one is
/// written to the stock log.
/// </summary>
public sealed class Product : AggregateRoot<ProductId>
{
    public const int MaxVariants = 100;
    public const int MaxExtras = 30;
    public const int MaxMedia = 20;

    private readonly List<ProductVariant> _variants = [];
    private readonly List<ProductExtra> _extras = [];
    private readonly List<MediaItem> _media = [];
    private readonly List<StockMovement> _stockMovements = [];

    public const int MaxSearchTextLength = 2000;

    private Product(ProductId id, Guid storeId, ProductCategoryId categoryId, ProductContent content, Money price, Barcode? barcode, Sku? sku, Guid createdBy, DateTimeOffset now)
        : base(id)
    {
        StoreId = storeId;
        CategoryId = categoryId;
        Content = content;
        Price = price;
        Barcode = barcode;
        Sku = sku;
        CreatedBy = createdBy;
        CreatedAtUtc = now;
        Approval = Approval.Submit(now);
        SearchText = BuildSearchText();
    }

    /// <summary>Required by EF Core.</summary>
    private Product()
    {
        Content = null!;
        Price = null!;
        Approval = null!;
    }

    public Guid StoreId { get; private set; }

    public ProductCategoryId CategoryId { get; private set; }

    public ProductContent Content { get; private set; }

    /// <summary>Full price, always in the store currency.</summary>
    public Money Price { get; private set; }

    public Barcode? Barcode { get; private set; }

    public Sku? Sku { get; private set; }

    /// <summary>Stock of a product without colors/sizes (0 once it has variants).</summary>
    public int BaseStock { get; private set; }

    public Approval Approval { get; private set; }

    public bool IsArchived { get; private set; }

    /// <summary>Last real stock change. Written on the product row so parallel stock writers always conflict.</summary>
    public DateTimeOffset? StockUpdatedAtUtc { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Lower-case names in every language, SKU and barcode: what catalog searches match against.</summary>
    public string SearchText { get; private set; } = string.Empty;

    public IReadOnlyList<ProductVariant> Variants => _variants.AsReadOnly();

    public IReadOnlyList<ProductExtra> Extras => _extras.AsReadOnly();

    public IReadOnlyList<MediaItem> Media => _media.AsReadOnly();

    public IReadOnlyList<StockMovement> StockMovements => _stockMovements.AsReadOnly();

    public bool HasVariants => _variants.Count > 0;

    /// <summary>Computed: the sum of the variants, or the base stock.</summary>
    public int TotalStock => HasVariants ? _variants.Sum(v => v.Stock) : BaseStock;

    /// <summary>Approved and not archived (the store state is checked by the caller).</summary>
    public bool IsVisible => Approval.IsApproved && !IsArchived;

    public static Result<Product> Create(
        Guid storeId,
        ProductCategoryId categoryId,
        ProductContent content,
        Money price,
        Barcode? barcode,
        Sku? sku,
        Guid createdBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(price);

        if (price.Amount <= 0)
        {
            return ListingErrors.PriceInvalid;
        }

        var product = new Product(new ProductId(Guid.CreateVersion7(now)), storeId, categoryId, content, price, barcode, sku, createdBy, now);
        product.Raise(new ProductCreated(product.Id, storeId, now));
        product.Raise(new ProductSubmittedForReview(product.Id, storeId, now));
        return product;
    }

    /// <summary>Stock of one variant (or of the product when <paramref name="variantId"/> is null); null when it does not fit.</summary>
    public int? AvailableFor(Guid? variantId)
    {
        if (variantId is null)
        {
            return HasVariants ? null : BaseStock;
        }

        return _variants.FirstOrDefault(v => v.Id == variantId)?.Stock;
    }

    // ---- Content (back to Pending) ------------------------------------------------------------------------------

    public Result UpdateDetails(ProductCategoryId categoryId, ProductContent content, Money price, Barcode? barcode, Sku? sku, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(price);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var priceOk = CheckPrice(price);
        if (priceOk.IsFailure)
        {
            return priceOk;
        }

        if (sku is not null && _variants.Any(v => v.Sku == sku))
        {
            return ListingErrors.SkuDuplicate(sku.Value);
        }

        if (categoryId == CategoryId && content == Content && price == Price && barcode == Barcode && sku == Sku)
        {
            return Result.Success();
        }

        CategoryId = categoryId;
        Content = content;
        Price = price;
        Barcode = barcode;
        Sku = sku;
        SearchText = BuildSearchText();
        Resubmit(now);
        return Result.Success();
    }

    public Result<Guid> AddVariant(string? color, string? size, Sku? sku, int initialStock, Guid actorId, DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        var cleanColor = CleanOption(color);
        var cleanSize = CleanOption(size);
        if ((cleanColor is null && cleanSize is null)
            || cleanColor?.Length > ProductVariant.MaxOptionLength || cleanSize?.Length > ProductVariant.MaxOptionLength)
        {
            return ListingErrors.VariantOptionRequired(ProductVariant.MaxOptionLength);
        }

        if (_variants.Count >= MaxVariants)
        {
            return ListingErrors.TooManyVariants(MaxVariants);
        }

        if (_variants.Any(v => v.Matches(cleanColor, cleanSize)))
        {
            return ListingErrors.VariantDuplicate;
        }

        if (sku is not null && (sku == Sku || _variants.Any(v => v.Sku == sku)))
        {
            return ListingErrors.SkuDuplicate(sku.Value);
        }

        if (!HasVariants && BaseStock > 0)
        {
            return ListingErrors.BaseStockNotEmpty;
        }

        if (initialStock < 0)
        {
            return ListingErrors.StockQuantityInvalid;
        }

        var variant = new ProductVariant(Guid.CreateVersion7(now), cleanColor, cleanSize, sku);
        _variants.Add(variant);
        if (initialStock > 0)
        {
            variant.SetStock(initialStock);
            _stockMovements.Add(new StockMovement(variant.Id, initialStock, initialStock, StockSource.Manual, null, actorId, now));
        }

        Resubmit(now);
        return variant.Id;
    }

    public Result RemoveVariant(Guid variantId, DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var variant = _variants.FirstOrDefault(v => v.Id == variantId);
        if (variant is null)
        {
            return ListingErrors.VariantNotFound;
        }

        if (variant.Stock > 0)
        {
            return ListingErrors.VariantHasStock;
        }

        _variants.Remove(variant);
        Resubmit(now);
        return Result.Success();
    }

    /// <summary>Changes a variant's color, size or SKU (content: back to Pending). Its stock stays.</summary>
    public Result UpdateVariant(Guid variantId, string? color, string? size, Sku? sku, DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var variant = _variants.FirstOrDefault(v => v.Id == variantId);
        if (variant is null)
        {
            return ListingErrors.VariantNotFound;
        }

        var cleanColor = CleanOption(color);
        var cleanSize = CleanOption(size);
        if ((cleanColor is null && cleanSize is null)
            || cleanColor?.Length > ProductVariant.MaxOptionLength || cleanSize?.Length > ProductVariant.MaxOptionLength)
        {
            return ListingErrors.VariantOptionRequired(ProductVariant.MaxOptionLength);
        }

        if (_variants.Any(v => v.Id != variantId && v.Matches(cleanColor, cleanSize)))
        {
            return ListingErrors.VariantDuplicate;
        }

        if (sku is not null && (sku == Sku || _variants.Any(v => v.Id != variantId && v.Sku == sku)))
        {
            return ListingErrors.SkuDuplicate(sku.Value);
        }

        if (variant.Matches(cleanColor, cleanSize) && variant.Sku == sku)
        {
            return Result.Success();
        }

        variant.Change(cleanColor, cleanSize, sku);
        Resubmit(now);
        return Result.Success();
    }

    public Result<Guid> AddExtra(LocalizedText name, Money price, DateTimeOffset now)
    {
        var checkedExtra = CheckExtra(name, price);
        if (checkedExtra.IsFailure)
        {
            return checkedExtra.Error;
        }

        if (_extras.Count >= MaxExtras)
        {
            return ListingErrors.TooManyExtras(MaxExtras);
        }

        var extra = new ProductExtra(Guid.CreateVersion7(now), name, price);
        _extras.Add(extra);
        Resubmit(now);
        return extra.Id;
    }

    /// <summary>Changing the name or price sends the product back to Pending; switching availability alone does not.</summary>
    public Result UpdateExtra(Guid extraId, LocalizedText name, Money price, bool isAvailable, DateTimeOffset now)
    {
        var checkedExtra = CheckExtra(name, price);
        if (checkedExtra.IsFailure)
        {
            return checkedExtra;
        }

        var extra = _extras.FirstOrDefault(e => e.Id == extraId);
        if (extra is null)
        {
            return ListingErrors.ExtraNotFound;
        }

        var contentChanged = extra.Name != name || extra.Price != price;
        extra.Update(name, price, isAvailable);
        if (contentChanged)
        {
            Resubmit(now);
        }

        return Result.Success();
    }

    public Result RemoveExtra(Guid extraId, DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        var extra = _extras.FirstOrDefault(e => e.Id == extraId);
        if (extra is null)
        {
            return ListingErrors.ExtraNotFound;
        }

        _extras.Remove(extra);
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
            return ListingErrors.Panorama360NotAllowed;
        }

        if (_media.Count >= MaxMedia)
        {
            return ListingErrors.TooManyMedia(MaxMedia);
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
            return ListingErrors.MediaNotFound;
        }

        Resubmit(now);
        return Result.Success();
    }

    // ---- Stock (no approval) -------------------------------------------------------------------------------------

    /// <summary>
    /// The single way stock changes (manual, file, integration, orders). All lines apply or none; the result can never
    /// be negative; every real change is logged with its source, reference and actor.
    /// </summary>
    public Result ApplyStock(IReadOnlyList<StockChange> changes, StockSource source, string? reference, Guid? actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(changes);

        if (IsArchived && source != StockSource.OrderCancelled)
        {
            return ListingErrors.Archived;
        }

        if (changes.Count == 0)
        {
            return ListingErrors.StockNoLines;
        }

        var planned = new Dictionary<Guid, int>();
        int? plannedBase = null;
        foreach (var change in changes)
        {
            var current = CurrentFor(change.VariantId, planned, plannedBase);
            if (current.IsFailure)
            {
                return current.Error;
            }

            if (change.Mode == StockChangeMode.Set && change.Quantity < 0)
            {
                return ListingErrors.StockQuantityInvalid;
            }

            var next = change.Mode == StockChangeMode.Set ? change.Quantity : current.Value + change.Quantity;
            if (next < 0)
            {
                return ListingErrors.StockInsufficient(current.Value);
            }

            if (change.VariantId is { } variantId)
            {
                planned[variantId] = next;
            }
            else
            {
                plannedBase = next;
            }
        }

        var cleanReference = reference?.Trim() is { Length: > 0 } text
            ? text[..Math.Min(text.Length, StockMovement.MaxReferenceLength)]
            : null;
        var changed = false;

        if (plannedBase is { } baseStock && baseStock != BaseStock)
        {
            _stockMovements.Add(new StockMovement(null, baseStock - BaseStock, baseStock, source, cleanReference, actorId, now));
            BaseStock = baseStock;
            changed = true;
        }

        foreach (var (variantId, quantity) in planned)
        {
            var variant = _variants.First(v => v.Id == variantId);
            if (quantity == variant.Stock)
            {
                continue;
            }

            _stockMovements.Add(new StockMovement(variantId, quantity - variant.Stock, quantity, source, cleanReference, actorId, now));
            variant.SetStock(quantity);
            changed = true;
        }

        if (changed)
        {
            StockUpdatedAtUtc = now;
            Raise(new ProductStockChanged(Id, TotalStock, source, now));
        }

        return Result.Success();
    }

    // ---- Team ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// Approves the waiting content; <paramref name="final"/> is the merchant's content completed in every language the
    /// platform offers (<paramref name="requiredLanguages"/>, from the settings).
    /// </summary>
    public Result Approve(ProductContent final, IReadOnlyCollection<LanguageCode> requiredLanguages, Guid reviewerId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(requiredLanguages);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (final.FirstMissingLanguage(requiredLanguages) is { } missing)
        {
            return ListingErrors.TranslationMissing(missing);
        }

        // The team translates the merchant's texts; it cannot drop the description or a feature by leaving it out.
        if ((Content.Description is not null && final.Description is null) || final.Features.Count != Content.Features.Count)
        {
            return ListingErrors.TranslationMissing(requiredLanguages.Count > 0 ? requiredLanguages.First() : Content.SourceLanguage);
        }

        var decided = Approval.Approve(reviewerId, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        Approval = decided.Value;
        Content = final;
        SearchText = BuildSearchText();
        Raise(new ProductApproved(Id, reviewerId, now));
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
        Raise(new ProductRejected(Id, decided.Value.LastReview!.Reason!, reviewerId, now));
        return Result.Success();
    }

    /// <summary>The merchant's "delete": hidden for good, kept for past orders.</summary>
    public Result Archive(DateTimeOffset now)
    {
        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        IsArchived = true;
        Raise(new ProductArchived(Id, now));
        return Result.Success();
    }

    /// <summary>Brings an archived product back; it waits for the team again before it shows (decision of 2026-12-05).</summary>
    public Result Unarchive(DateTimeOffset now)
    {
        if (!IsArchived)
        {
            return ListingErrors.NotArchived;
        }

        IsArchived = false;
        Resubmit(now);
        return Result.Success();
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------------

    private string BuildSearchText()
    {
        var parts = Content.Name.Values.Values.Append(Sku?.Value).Append(Barcode?.Value).Where(p => !string.IsNullOrWhiteSpace(p));
        var text = string.Join(' ', parts!).ToLowerInvariant();
        return text.Length > MaxSearchTextLength ? text[..MaxSearchTextLength] : text;
    }

    private static string? CleanOption(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private Result EnsureEditable() => IsArchived ? ListingErrors.Archived : Result.Success();

    private Result CheckPrice(Money price)
    {
        if (price.Currency != Price.Currency)
        {
            return ListingErrors.CurrencyMismatch(Price.Currency);
        }

        return price.Amount <= 0 ? ListingErrors.PriceInvalid : Result.Success();
    }

    private Result CheckExtra(LocalizedText name, Money price)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(price);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (!name.Has(Content.SourceLanguage) || name.Values.Values.Any(v => v.Length > ProductExtra.MaxNameLength))
        {
            return ListingErrors.ExtraNameInvalid(ProductExtra.MaxNameLength);
        }

        if (price.Currency != Price.Currency)
        {
            return ListingErrors.CurrencyMismatch(Price.Currency);
        }

        return price.Amount < 0 ? ListingErrors.ExtraPriceInvalid : Result.Success();
    }

    private Result<int> CurrentFor(Guid? variantId, Dictionary<Guid, int> planned, int? plannedBase)
    {
        if (variantId is null)
        {
            return HasVariants ? ListingErrors.VariantRequired : plannedBase ?? BaseStock;
        }

        if (!HasVariants)
        {
            return ListingErrors.VariantNotExpected;
        }

        var variant = _variants.FirstOrDefault(v => v.Id == variantId);
        if (variant is null)
        {
            return ListingErrors.VariantNotFound;
        }

        return planned.TryGetValue(variant.Id, out var quantity) ? quantity : variant.Stock;
    }

    private void Resubmit(DateTimeOffset now)
    {
        Approval = Approval.Submit(now);
        Raise(new ProductSubmittedForReview(Id, StoreId, now));
    }
}
