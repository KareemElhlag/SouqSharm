using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Contracts;

/// <summary>Kind of listing. v1 sells physical products only; services, trips and hotels come later.</summary>
public enum ListingKind
{
    PhysicalProduct = 1,
}

/// <summary>Why a line cannot be bought right now (null on <see cref="PurchaseQuote.Block"/> = it can).</summary>
public enum PurchaseBlock
{
    NotFound = 1,
    NotVisible = 2,
    StoreUnavailable = 3,
    VariantRequired = 4,
    VariantNotFound = 5,
    ExtraUnavailable = 6,
    OutOfStock = 7,
}

/// <summary>One line the customer wants: product, color/size, chosen extras, quantity.</summary>
public sealed record PurchaseLineRequest(Guid ProductId, Guid? VariantId, IReadOnlyList<Guid> ExtraIds, int Quantity);

public sealed record QuotedExtra(Guid ExtraId, LocalizedText Name, Money Price);

/// <summary>
/// Prices of one line in the store currency. <see cref="Unit"/> is after the running offer; <see cref="Discount"/> is
/// what the offer takes off; <see cref="Extras"/> is the chosen extras per unit (never discounted).
/// </summary>
public sealed record QuotedPrice(Money Full, Money Discount, Money Unit, Money Extras)
{
    /// <summary>What one piece costs with its extras.</summary>
    public Money UnitWithExtras => Unit.Add(Extras).Value;
}

/// <summary>
/// The answer for one requested line, in the same order as the request. <see cref="Name"/> and <see cref="Price"/>
/// are null only when the product does not exist (<see cref="PurchaseBlock.NotFound"/>).
/// </summary>
public sealed record PurchaseQuote(
    Guid ProductId,
    Guid? VariantId,
    Guid StoreId,
    ListingKind Kind,
    LocalizedText? Name,
    string? VariantLabel,
    IReadOnlyList<QuotedExtra> Extras,
    QuotedPrice? Price,
    int Available,
    PurchaseBlock? Block)
{
    public bool CanBuy(int quantity) => Block is null && Price is not null && quantity > 0 && quantity <= Available;
}

/// <summary>Prices and availability for the cart and the checkout (read at the moment of the call).</summary>
public interface IListingCatalog
{
    Task<IReadOnlyList<PurchaseQuote>> QuoteAsync(IReadOnlyList<PurchaseLineRequest> lines, CancellationToken cancellationToken = default);
}

public sealed record StockReservationLine(Guid ProductId, Guid? VariantId, int Quantity);

/// <summary>
/// Takes stock when a purchase request is created (Requested) and gives it back when it is cancelled (Q2).
/// All lines or none; logged in the stock log with the order number as reference.
/// </summary>
public interface IStockReservations
{
    Task<Result> ReserveAsync(IReadOnlyList<StockReservationLine> lines, string reference, CancellationToken cancellationToken = default);

    Task<Result> ReleaseAsync(IReadOnlyList<StockReservationLine> lines, string reference, CancellationToken cancellationToken = default);
}

/// <summary>For Stores: whether a store already has products (its currency is then locked).</summary>
public interface IStoreListings
{
    Task<bool> HasProductsAsync(Guid storeId, CancellationToken cancellationToken = default);
}
