using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Offers;

public readonly record struct ProductOfferId(Guid Value) : IStronglyTypedId<Guid>
{
    public static ProductOfferId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

public enum OfferKind
{
    /// <summary>Percent off the price (1–99).</summary>
    Percent = 1,

    /// <summary>A fixed amount off, in the store currency, less than the price.</summary>
    Fixed = 2,
}

/// <summary>
/// A time-limited discount on one product (decision 11). It has its own approval: while it waits the product keeps
/// selling at the full price. It counts only when approved, not cancelled and inside its period. One offer per
/// product at a time (Q15, checked by the caller against the product's other offers). Coupons come later.
/// </summary>
public sealed class ProductOffer : AggregateRoot<ProductOfferId>
{
    private ProductOffer(ProductOfferId id, ProductId productId, Guid storeId, OfferKind kind, decimal value, DateTimeOffset startsAt, DateTimeOffset endsAt, Guid createdBy, DateTimeOffset now)
        : base(id)
    {
        ProductId = productId;
        StoreId = storeId;
        Kind = kind;
        Value = value;
        StartsAtUtc = startsAt;
        EndsAtUtc = endsAt;
        CreatedBy = createdBy;
        Approval = Approval.Submit(now);
    }

    /// <summary>Required by EF Core.</summary>
    private ProductOffer()
    {
        Approval = null!;
    }

    public ProductId ProductId { get; private set; }

    public Guid StoreId { get; private set; }

    public OfferKind Kind { get; private set; }

    /// <summary>Percent (1–99) or an amount in the store currency, by <see cref="Kind"/>.</summary>
    public decimal Value { get; private set; }

    public DateTimeOffset StartsAtUtc { get; private set; }

    public DateTimeOffset EndsAtUtc { get; private set; }

    public Approval Approval { get; private set; }

    public bool IsCancelled { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>Still able to apply (pending or approved, not cancelled): these may not overlap for one product.</summary>
    public bool IsOpen => !IsCancelled && Approval.State != ApprovalState.Rejected;

    public static Result<ProductOffer> Create(Product product, OfferKind kind, decimal value, DateTimeOffset startsAt, DateTimeOffset endsAt, Guid createdBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(product);

        var valid = Validate(product.Price, kind, value, startsAt, endsAt, now);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        return new ProductOffer(new ProductOfferId(Guid.CreateVersion7(now)), product.Id, product.StoreId, kind, value, startsAt, endsAt, createdBy, now);
    }

    public bool IsActiveAt(DateTimeOffset now) => Approval.IsApproved && !IsCancelled && StartsAtUtc <= now && now < EndsAtUtc;

    public bool Overlaps(DateTimeOffset startsAt, DateTimeOffset endsAt) => IsOpen && startsAt < EndsAtUtc && StartsAtUtc < endsAt;

    /// <summary>
    /// What this offer takes off <paramref name="price"/> (rounded to the currency's smallest unit). Zero if the
    /// discount would leave nothing to pay (the product price was lowered after the offer was approved).
    /// </summary>
    public Money DiscountOn(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);

        var amount = Kind == OfferKind.Percent
            ? decimal.Round(price.Amount * Value / 100m, price.Currency.DecimalPlaces, MidpointRounding.AwayFromZero)
            : Value;

        return amount <= 0 || amount >= price.Amount ? Money.Zero(price.Currency) : Money.Create(amount, price.Currency).Value;
    }

    /// <summary>Changing the terms sends the offer back to Pending (it stops applying until approved).</summary>
    public Result Change(Money productPrice, OfferKind kind, decimal value, DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(productPrice);

        if (IsCancelled || EndsAtUtc <= now)
        {
            return ListingErrors.OfferClosed;
        }

        var valid = Validate(productPrice, kind, value, startsAt, endsAt, now);
        if (valid.IsFailure)
        {
            return valid;
        }

        Kind = kind;
        Value = value;
        StartsAtUtc = startsAt;
        EndsAtUtc = endsAt;
        Approval = Approval.Submit(now);
        return Result.Success();
    }

    public Result Approve(Guid reviewerId, DateTimeOffset now)
    {
        if (IsCancelled)
        {
            return ListingErrors.OfferClosed;
        }

        var decided = Approval.Approve(reviewerId, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        Approval = decided.Value;
        Raise(new ProductOfferApproved(Id, ProductId, now));
        return Result.Success();
    }

    public Result Reject(Guid reviewerId, string? reason, DateTimeOffset now)
    {
        var decided = Approval.Reject(reviewerId, reason, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        Approval = decided.Value;
        Raise(new ProductOfferRejected(Id, ProductId, decided.Value.LastReview!.Reason!, reviewerId, now));
        return Result.Success();
    }

    public Result Cancel(DateTimeOffset now)
    {
        if (IsCancelled)
        {
            return ListingErrors.OfferClosed;
        }

        IsCancelled = true;
        Raise(new ProductOfferCancelled(Id, ProductId, now));
        return Result.Success();
    }

    private static Result Validate(Money price, OfferKind kind, decimal value, DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset now)
    {
        if (endsAt <= startsAt || endsAt <= now)
        {
            return ListingErrors.OfferPeriodInvalid;
        }

        return kind switch
        {
            OfferKind.Percent when value is >= 1 and <= 99 => Result.Success(),
            OfferKind.Percent => ListingErrors.OfferValueInvalid,
            OfferKind.Fixed when value > 0 && value < price.Amount && decimal.Round(value, price.Currency.DecimalPlaces) == value => Result.Success(),
            OfferKind.Fixed => ListingErrors.OfferFixedTooHigh(price),
            _ => ListingErrors.OfferValueInvalid,
        };
    }
}

public sealed record ProductOfferApproved(ProductOfferId OfferId, ProductId ProductId, DateTimeOffset At) : DomainEvent(At);

public sealed record ProductOfferCancelled(ProductOfferId OfferId, ProductId ProductId, DateTimeOffset At) : DomainEvent(At);

/// <summary>The team rejected the offer (the store owner is notified). Added with the event-driven notices: Reject used to raise nothing.</summary>
public sealed record ProductOfferRejected(ProductOfferId OfferId, ProductId ProductId, string Reason, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);
