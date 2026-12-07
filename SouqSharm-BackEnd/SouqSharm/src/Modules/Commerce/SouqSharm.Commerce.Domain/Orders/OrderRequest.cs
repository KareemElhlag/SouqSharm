using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Commerce.Domain.Orders;

public readonly record struct OrderRequestId(Guid Value) : IStronglyTypedId<Guid>
{
    public static OrderRequestId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Purchase request statuses, in order. Only the team changes them (Q7, Q8).</summary>
public enum OrderStatus
{
    Requested = 1,
    Contacted = 2,
    Paid = 3,
    Shipped = 4,
    Delivered = 5,
    Cancelled = 6,

    /// <summary>
    /// Paused while the customer's account (or the store and its owner) is suspended. Not a step of the flow: the request
    /// goes back to the status it had (kept in the status log) when the account is restored.
    /// </summary>
    OnHold = 7,
}

/// <summary>
/// A purchase request for one store (Q5): created at checkout, then followed by the team on WhatsApp.
/// Prices, names and discounts are copied at creation and never change afterwards. Statuses only move forward
/// (a step may be skipped); Cancelled is possible until Shipped, with a reason. Every change is logged.
/// Payment is in the store currency (decision 10). The estimate in the customer's currency is off until a rate
/// provider is chosen.
/// </summary>
public sealed class OrderRequest : AggregateRoot<OrderRequestId>
{
    public const int MaxNoteLength = 1000;

    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderStatusChange> _statusLog = [];

    private OrderRequest(
        OrderRequestId id,
        string number,
        Guid checkoutId,
        string idempotencyKey,
        Guid customerId,
        string customerName,
        string customerLanguage,
        Guid storeId,
        string storeNumber,
        LocalizedText? storeName,
        Currency currency,
        DateTimeOffset now)
        : base(id)
    {
        Number = number;
        CheckoutId = checkoutId;
        IdempotencyKey = idempotencyKey;
        CustomerId = customerId;
        CustomerName = customerName;
        CustomerLanguage = customerLanguage;
        StoreId = storeId;
        StoreNumber = storeNumber;
        StoreName = storeName;
        Currency = currency;
        Status = OrderStatus.Requested;
        CreatedAtUtc = now;
        Subtotal = Money.Zero(currency);
        Discount = Money.Zero(currency);
        Total = Money.Zero(currency);
    }

    /// <summary>Required by EF Core.</summary>
    private OrderRequest()
    {
        Number = string.Empty;
        IdempotencyKey = string.Empty;
        CustomerName = string.Empty;
        CustomerLanguage = string.Empty;
        StoreNumber = string.Empty;
        Currency = null!;
        Subtotal = null!;
        Discount = null!;
        Total = null!;
    }

    /// <summary>Human number from a sequence, e.g. "SO-100045" (shown on WhatsApp).</summary>
    public string Number { get; private set; }

    /// <summary>Groups the requests of one checkout (one WhatsApp message).</summary>
    public Guid CheckoutId { get; private set; }

    public string IdempotencyKey { get; private set; }

    public Guid CustomerId { get; private set; }

    public string CustomerName { get; private set; }

    public string CustomerLanguage { get; private set; }

    public Guid StoreId { get; private set; }

    public string StoreNumber { get; private set; }

    public LocalizedText? StoreName { get; private set; }

    public Currency Currency { get; private set; }

    public Money Subtotal { get; private set; }

    public Money Discount { get; private set; }

    public Money Total { get; private set; }

    public OrderStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>False only between a cancellation and the stock being given back.</summary>
    public bool StockReleased { get; private set; } = true;

    public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

    public IReadOnlyList<OrderStatusChange> StatusLog => _statusLog.AsReadOnly();

    public bool IsOpen => Status is not (OrderStatus.Delivered or OrderStatus.Cancelled);

    public static Result<OrderRequest> Place(
        string number,
        Guid checkoutId,
        string idempotencyKey,
        Guid customerId,
        string customerName,
        string customerLanguage,
        Guid storeId,
        string storeNumber,
        LocalizedText? storeName,
        Currency currency,
        IReadOnlyList<OrderLine> lines,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
        {
            return CommerceErrors.EmptyCart;
        }

        if (lines.Any(l => l.Total.Currency != currency))
        {
            return MoneyErrors.CurrencyMismatch(currency, lines.First(l => l.Total.Currency != currency).Total.Currency);
        }

        var order = new OrderRequest(new OrderRequestId(Guid.CreateVersion7(now)), number, checkoutId, idempotencyKey, customerId, customerName, customerLanguage, storeId, storeNumber, storeName, currency, now);
        order._lines.AddRange(lines);
        order.Subtotal = Sum(currency, lines.Select(l => l.Subtotal));
        order.Discount = Sum(currency, lines.Select(l => l.Discount));
        order.Total = Sum(currency, lines.Select(l => l.Total));
        order._statusLog.Add(new OrderStatusChange(null, OrderStatus.Requested, null, customerId, now));
        order.Raise(new OrderRequested(order.Id, order.Number, storeId, customerId, now));
        return order;
    }

    /// <summary>
    /// Moves forward (Contacted, Paid, Shipped, Delivered; steps may be skipped). Cancelling goes through
    /// <see cref="Cancel"/>.
    /// </summary>
    public Result MoveTo(OrderStatus status, string? note, Guid actorId, DateTimeOffset now)
    {
        if (status == OrderStatus.Cancelled)
        {
            return Cancel(note, actorId, now);
        }

        // On hold: nothing moves until the account is restored (cancelling is still allowed).
        if (!Enum.IsDefined(status) || !IsOpen || Status == OrderStatus.OnHold || status == OrderStatus.OnHold || status <= Status)
        {
            return CommerceErrors.InvalidTransition(Status.ToString(), status.ToString());
        }

        var text = Clean(note);
        if (text?.Length > MaxNoteLength)
        {
            return CommerceErrors.ReasonRequired(MaxNoteLength);
        }

        Log(status, text, actorId, now);
        return Result.Success();
    }

    /// <summary>Requested, Contacted and Paid can be put on hold; Shipped, Delivered and Cancelled cannot.</summary>
    public bool CanBeHeld => Status is OrderStatus.Requested or OrderStatus.Contacted or OrderStatus.Paid;

    /// <summary>
    /// Pauses the request because an account was suspended. The status it had stays in the status log (from), with who
    /// did it, why and when; the stock stays reserved.
    /// </summary>
    public Result Hold(string? reason, Guid actorId, DateTimeOffset now)
    {
        if (!CanBeHeld)
        {
            return CommerceErrors.InvalidTransition(Status.ToString(), nameof(OrderStatus.OnHold));
        }

        var text = Clean(reason);
        if (text is null || text.Length > MaxNoteLength)
        {
            return CommerceErrors.ReasonRequired(MaxNoteLength);
        }

        Log(OrderStatus.OnHold, text, actorId, now);
        return Result.Success();
    }

    /// <summary>Back to the status before the hold (from the status log). A request back in Requested gets a new 48 h from now.</summary>
    public Result Release(string? note, Guid actorId, DateTimeOffset now)
    {
        if (Status != OrderStatus.OnHold)
        {
            return CommerceErrors.InvalidTransition(Status.ToString(), "Released");
        }

        var held = _statusLog.Where(c => c.To == OrderStatus.OnHold).OrderBy(c => c.AtUtc).LastOrDefault();
        Log(held?.From ?? OrderStatus.Requested, Clean(note), actorId, now);
        return Result.Success();
    }

    /// <summary>When the request last entered Requested (placed, or released from a hold).</summary>
    public DateTimeOffset RequestedSinceUtc =>
        _statusLog.Where(c => c.To == OrderStatus.Requested).Select(c => (DateTimeOffset?)c.AtUtc).Max() ?? CreatedAtUtc;

    /// <summary>
    /// Cancels before shipping, with a reason. The stock must then be given back by the caller
    /// (<see cref="StockReleased"/> stays false until <see cref="MarkStockReleased"/>).
    /// </summary>
    public Result Cancel(string? reason, Guid? actorId, DateTimeOffset now)
    {
        if (Status is OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Cancelled)
        {
            return CommerceErrors.InvalidTransition(Status.ToString(), nameof(OrderStatus.Cancelled));
        }

        var text = Clean(reason);
        if (text is null || text.Length > MaxNoteLength)
        {
            return CommerceErrors.ReasonRequired(MaxNoteLength);
        }

        Log(OrderStatus.Cancelled, text, actorId, now);
        StockReleased = false;
        return Result.Success();
    }

    /// <summary>
    /// Q9: a request still Requested <paramref name="ttl"/> after it entered Requested is cancelled by the system. A request
    /// on hold is never stale; after a release the time counts again from the release.
    /// </summary>
    public bool IsStale(DateTimeOffset now, TimeSpan ttl) => Status == OrderStatus.Requested && RequestedSinceUtc + ttl <= now;

    public void MarkStockReleased() => StockReleased = true;

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static Money Sum(Currency currency, IEnumerable<Money> values) =>
        values.Aggregate(Money.Zero(currency), (sum, value) => sum.Add(value).Value);

    private void Log(OrderStatus to, string? note, Guid? actorId, DateTimeOffset now)
    {
        _statusLog.Add(new OrderStatusChange(Status, to, note, actorId, now));
        var from = Status;
        Status = to;
        Raise(new OrderStatusChanged(Id, Number, from, to, now));
    }
}

/// <summary>A copied line: what was bought, at which price, with which extras. Never changes.</summary>
public sealed class OrderLine : Entity<Guid>
{
    private readonly List<OrderLineExtra> _extras = [];

    private OrderLine(Guid id, Guid productId, Guid? variantId, LocalizedText name, string? variantLabel, Money unitPrice, Money unitDiscount, Money extrasUnitPrice, int quantity)
        : base(id)
    {
        ProductId = productId;
        VariantId = variantId;
        Name = name;
        VariantLabel = variantLabel;
        UnitPrice = unitPrice;
        UnitDiscount = unitDiscount;
        ExtrasUnitPrice = extrasUnitPrice;
        Quantity = quantity;
        Subtotal = unitPrice.Add(extrasUnitPrice).Value.Multiply(quantity).Value;
        Discount = unitDiscount.Multiply(quantity).Value;
        Total = Subtotal.Subtract(Discount).Value;
    }

    /// <summary>Required by EF Core.</summary>
    private OrderLine()
    {
        Name = null!;
        UnitPrice = null!;
        UnitDiscount = null!;
        ExtrasUnitPrice = null!;
        Subtotal = null!;
        Discount = null!;
        Total = null!;
    }

    public Guid ProductId { get; private set; }

    public Guid? VariantId { get; private set; }

    public LocalizedText Name { get; private set; }

    public string? VariantLabel { get; private set; }

    /// <summary>Full unit price before the offer.</summary>
    public Money UnitPrice { get; private set; }

    public Money UnitDiscount { get; private set; }

    public Money ExtrasUnitPrice { get; private set; }

    public int Quantity { get; private set; }

    public Money Subtotal { get; private set; }

    public Money Discount { get; private set; }

    public Money Total { get; private set; }

    public IReadOnlyList<OrderLineExtra> Extras => _extras.AsReadOnly();

    public static OrderLine Create(
        Guid productId,
        Guid? variantId,
        LocalizedText name,
        string? variantLabel,
        Money unitPrice,
        Money unitDiscount,
        IReadOnlyList<OrderLineExtra> extras,
        int quantity,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(unitPrice);
        ArgumentNullException.ThrowIfNull(unitDiscount);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);

        var extrasPrice = extras.Aggregate(Money.Zero(unitPrice.Currency), (sum, e) => sum.Add(e.Price).Value);
        var line = new OrderLine(Guid.CreateVersion7(now), productId, variantId, name, variantLabel, unitPrice, unitDiscount, extrasPrice, quantity);
        line._extras.AddRange(extras);
        return line;
    }
}

/// <summary>A chosen extra, copied with its name and price.</summary>
public sealed record OrderLineExtra(Guid ExtraId, LocalizedText Name, Money Price);

/// <summary>One status change (append-only). <see cref="ActorId"/> null = the system (expiry).</summary>
public sealed class OrderStatusChange : Entity<Guid>
{
    internal OrderStatusChange(OrderStatus? from, OrderStatus to, string? note, Guid? actorId, DateTimeOffset atUtc)
        : base(Guid.CreateVersion7(atUtc))
    {
        From = from;
        To = to;
        Note = note;
        ActorId = actorId;
        AtUtc = atUtc;
    }

    /// <summary>Required by EF Core.</summary>
    private OrderStatusChange()
    {
    }

    public OrderStatus? From { get; private set; }

    public OrderStatus To { get; private set; }

    public string? Note { get; private set; }

    public Guid? ActorId { get; private set; }

    public DateTimeOffset AtUtc { get; private set; }
}

public sealed record OrderRequested(OrderRequestId OrderId, string Number, Guid StoreId, Guid CustomerId, DateTimeOffset At) : DomainEvent(At);

public sealed record OrderStatusChanged(OrderRequestId OrderId, string Number, OrderStatus From, OrderStatus To, DateTimeOffset At) : DomainEvent(At);
