using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Commerce.Domain.Carts;

public readonly record struct CartId(Guid Value) : IStronglyTypedId<Guid>
{
    public static CartId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Kind of cart. v1 has the physical-products cart only (decision 12); services/trips get their own later.</summary>
public enum CartType
{
    Physical = 1,
}

/// <summary>
/// One cart per customer per <see cref="CartType"/>. Lines may come from several stores. Each line remembers the
/// price the customer saw, so a later change can be shown before checkout. The cart reserves no stock.
/// </summary>
public sealed class Cart : AggregateRoot<CartId>
{
    public const int MaxLines = 50;
    public const int MaxQuantity = 99;

    private readonly List<CartLine> _lines = [];

    private Cart(CartId id, Guid customerId, CartType type)
        : base(id)
    {
        CustomerId = customerId;
        Type = type;
    }

    /// <summary>Required by EF Core.</summary>
    private Cart()
    {
    }

    public Guid CustomerId { get; private set; }

    public CartType Type { get; private set; }

    public IReadOnlyList<CartLine> Lines => _lines.AsReadOnly();

    public static Cart Open(Guid customerId, CartType type = CartType.Physical) => new(new CartId(Guid.CreateVersion7()), customerId, type);

    /// <summary>
    /// Adds the item, or raises the quantity of the same item (same product, variant and extras).
    /// <paramref name="unitPriceSeen"/> is the price shown now, extras included.
    /// </summary>
    public Result<Guid> Add(Guid productId, Guid? variantId, IReadOnlyCollection<Guid> extraIds, Guid storeId, Money unitPriceSeen, int quantity, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(extraIds);
        ArgumentNullException.ThrowIfNull(unitPriceSeen);

        var extras = extraIds.Distinct().Order().ToList();
        var line = _lines.FirstOrDefault(l => l.Matches(productId, variantId, extras));
        var total = (line?.Quantity ?? 0) + quantity;
        if (quantity < 1 || total > MaxQuantity)
        {
            return CommerceErrors.QuantityInvalid(MaxQuantity);
        }

        if (line is not null)
        {
            line.Change(total, unitPriceSeen);
            return line.Id;
        }

        if (_lines.Count >= MaxLines)
        {
            return CommerceErrors.TooManyLines(MaxLines);
        }

        var added = new CartLine(Guid.CreateVersion7(now), productId, variantId, extras, storeId, unitPriceSeen, quantity, now);
        _lines.Add(added);
        return added.Id;
    }

    /// <summary>How many of this exact item (product, variant, extras) are already in the cart.</summary>
    public int QuantityOf(Guid productId, Guid? variantId, IReadOnlyCollection<Guid> extraIds)
    {
        ArgumentNullException.ThrowIfNull(extraIds);
        var extras = extraIds.Distinct().Order().ToList();
        return _lines.FirstOrDefault(l => l.Matches(productId, variantId, extras))?.Quantity ?? 0;
    }

    public Result ChangeQuantity(Guid lineId, int quantity, Money unitPriceSeen)
    {
        ArgumentNullException.ThrowIfNull(unitPriceSeen);

        var line = _lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
        {
            return CommerceErrors.LineNotFound;
        }

        if (quantity is < 1 or > MaxQuantity)
        {
            return CommerceErrors.QuantityInvalid(MaxQuantity);
        }

        line.Change(quantity, unitPriceSeen);
        return Result.Success();
    }

    public Result Remove(Guid lineId) =>
        _lines.RemoveAll(l => l.Id == lineId) == 0 ? CommerceErrors.LineNotFound : Result.Success();

    /// <summary>After checkout: the ordered lines leave the cart.</summary>
    public void RemoveLines(IReadOnlyCollection<Guid> lineIds)
    {
        ArgumentNullException.ThrowIfNull(lineIds);
        _lines.RemoveAll(l => lineIds.Contains(l.Id));
    }

    /// <summary>The customer has now seen the current price (shown again after a refused checkout).</summary>
    public void Reprice(Guid lineId, Money unitPriceSeen)
    {
        ArgumentNullException.ThrowIfNull(unitPriceSeen);
        var line = _lines.FirstOrDefault(l => l.Id == lineId);
        line?.Change(line.Quantity, unitPriceSeen);
    }
}

public sealed class CartLine : Entity<Guid>
{
    private List<Guid> _extraIds = [];

    internal CartLine(Guid id, Guid productId, Guid? variantId, List<Guid> extraIds, Guid storeId, Money unitPriceSeen, int quantity, DateTimeOffset addedAtUtc)
        : base(id)
    {
        ProductId = productId;
        VariantId = variantId;
        _extraIds = extraIds;
        StoreId = storeId;
        UnitPriceSeen = unitPriceSeen;
        Quantity = quantity;
        AddedAtUtc = addedAtUtc;
    }

    /// <summary>Required by EF Core.</summary>
    private CartLine()
    {
        UnitPriceSeen = null!;
    }

    public Guid ProductId { get; private set; }

    public Guid? VariantId { get; private set; }

    public IReadOnlyList<Guid> ExtraIds => _extraIds;

    public Guid StoreId { get; private set; }

    /// <summary>Unit price with extras, in the store currency, as shown when the line was last added or changed.</summary>
    public Money UnitPriceSeen { get; private set; }

    public int Quantity { get; private set; }

    public DateTimeOffset AddedAtUtc { get; private set; }

    internal bool Matches(Guid productId, Guid? variantId, IReadOnlyList<Guid> sortedExtras) =>
        ProductId == productId && VariantId == variantId && _extraIds.SequenceEqual(sortedExtras);

    internal void Change(int quantity, Money unitPriceSeen)
    {
        Quantity = quantity;
        UnitPriceSeen = unitPriceSeen;
    }
}
