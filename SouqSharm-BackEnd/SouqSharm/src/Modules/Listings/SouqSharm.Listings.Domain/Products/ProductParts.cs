using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.Domain.Products;

/// <summary>Where a stock change came from. Every source goes through the same command and the same log.</summary>
public enum StockSource
{
    Manual = 1,
    File = 2,
    Integration = 3,

    /// <summary>Taken by a purchase request (Requested).</summary>
    Order = 4,

    /// <summary>Given back when a purchase request is cancelled.</summary>
    OrderCancelled = 5,
}

/// <summary><see cref="Set"/> replaces the quantity (counts, files, integrations); <see cref="Add"/> adds or removes.</summary>
public enum StockChangeMode
{
    Set = 1,
    Add = 2,
}

/// <summary>One requested change: which variant (null for a product without colors/sizes), how, how much.</summary>
public sealed record StockChange(Guid? VariantId, StockChangeMode Mode, int Quantity);

/// <summary>A color/size combination with its own stock (and optionally its own SKU).</summary>
public sealed class ProductVariant : Entity<Guid>
{
    public const int MaxOptionLength = 40;

    internal ProductVariant(Guid id, string? color, string? size, Sku? sku)
        : base(id)
    {
        Color = color;
        Size = size;
        Sku = sku;
    }

    /// <summary>Required by EF Core.</summary>
    private ProductVariant()
    {
    }

    /// <summary>Plain text as the merchant wrote it ("Red", "أحمر"); not translated in v1.</summary>
    public string? Color { get; private set; }

    public string? Size { get; private set; }

    public Sku? Sku { get; private set; }

    public int Stock { get; private set; }

    public string Label => string.Join(" / ", new[] { Color, Size }.Where(v => v is not null));

    internal bool Matches(string? color, string? size) =>
        string.Equals(Color, color, StringComparison.OrdinalIgnoreCase) && string.Equals(Size, size, StringComparison.OrdinalIgnoreCase);

    internal void SetStock(int quantity) => Stock = quantity;

    internal void Change(string? color, string? size, Sku? sku)
    {
        Color = color;
        Size = size;
        Sku = sku;
    }
}

/// <summary>An add-on the customer may pick with the product, for an extra price (0 = free).</summary>
public sealed class ProductExtra : Entity<Guid>
{
    public const int MaxNameLength = 100;

    internal ProductExtra(Guid id, LocalizedText name, Money price)
        : base(id)
    {
        Name = name;
        Price = price;
        IsAvailable = true;
    }

    /// <summary>Required by EF Core.</summary>
    private ProductExtra()
    {
        Name = null!;
        Price = null!;
    }

    public LocalizedText Name { get; private set; }

    public Money Price { get; private set; }

    public bool IsAvailable { get; private set; }

    internal void Update(LocalizedText name, Money price, bool isAvailable)
    {
        Name = name;
        Price = price;
        IsAvailable = isAvailable;
    }
}

/// <summary>One line of the stock log (append-only): what changed, by how much, why and who.</summary>
public sealed class StockMovement : Entity<Guid>
{
    public const int MaxReferenceLength = 100;

    internal StockMovement(Guid? variantId, int delta, int quantityAfter, StockSource source, string? reference, Guid? actorId, DateTimeOffset atUtc)
        : base(Guid.CreateVersion7(atUtc))
    {
        VariantId = variantId;
        Delta = delta;
        QuantityAfter = quantityAfter;
        Source = source;
        Reference = reference;
        ActorId = actorId;
        AtUtc = atUtc;
    }

    /// <summary>Required by EF Core.</summary>
    private StockMovement()
    {
    }

    public Guid? VariantId { get; private set; }

    public int Delta { get; private set; }

    public int QuantityAfter { get; private set; }

    public StockSource Source { get; private set; }

    /// <summary>File name, integration batch or order number.</summary>
    public string? Reference { get; private set; }

    /// <summary>Who did it (null for an integration or the system).</summary>
    public Guid? ActorId { get; private set; }

    public DateTimeOffset AtUtc { get; private set; }
}

public sealed record ProductCreated(ProductId ProductId, Guid StoreId, DateTimeOffset At) : DomainEvent(At);

/// <summary>Raised when new or changed content waits for the team (the product is hidden meanwhile).</summary>
public sealed record ProductSubmittedForReview(ProductId ProductId, Guid StoreId, DateTimeOffset At) : DomainEvent(At);

public sealed record ProductApproved(ProductId ProductId, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record ProductRejected(ProductId ProductId, string Reason, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record ProductArchived(ProductId ProductId, DateTimeOffset At) : DomainEvent(At);

public sealed record ProductStockChanged(ProductId ProductId, int TotalStock, StockSource Source, DateTimeOffset At) : DomainEvent(At);
