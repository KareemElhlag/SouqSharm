using SouqSharm.Listings.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Products;

/// <summary>Product: stock (no approval), the team decisions, archive and the private helpers.</summary>
public sealed partial class Product
{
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
