using System.Globalization;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.ExchangeRates;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Commerce.Application.Checkout;

/// <summary>
/// POST /api/checkout with an Idempotency-Key header. Turns the cart (or the chosen lines) into one purchase request
/// per store (Q5), takes the stock (Q2) and answers the numbers with the WhatsApp link to the team (decision 13).
/// The same key again returns the same requests.
/// </summary>
public sealed record CheckoutCommand(Guid CustomerId, string? IdempotencyKey, string? EstimateCurrency, IReadOnlyList<Guid>? LineIds) : ICommand<CheckoutResponse>;

public sealed record CheckoutResponse(Guid CheckoutId, IReadOnlyList<PlacedOrder> Orders, string WhatsAppUrl);

public sealed record PlacedOrder(Guid Id, string Number, Guid StoreId, decimal Total, string Currency, decimal? Estimate, string? EstimateCurrency);

internal sealed class CheckoutHandler(
    IAccountDirectory accounts,
    IStoreDirectory stores,
    IListingCatalog catalog,
    IStockReservations reservations,
    IExchangeRates rates,
    ICartRepository carts,
    IOrderRequestRepository orders,
    IOrderNumberSequence numbers,
    ICommerceSettings settings,
    ICommerceUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<CheckoutCommand, CheckoutResponse>
{
    public const int MaxKeyLength = 100;

    public async Task<Result<CheckoutResponse>> HandleAsync(CheckoutCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var key = command.IdempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > MaxKeyLength)
        {
            return CommerceErrors.KeyRequired(MaxKeyLength);
        }

        var config = await settings.GetAsync(cancellationToken).ConfigureAwait(false);

        // Same key again (double tap, retry after a timeout): the same answer, nothing new.
        var earlier = await orders.ListByIdempotencyKeyAsync(command.CustomerId, key, cancellationToken).ConfigureAwait(false);
        if (earlier.Count > 0)
        {
            return Respond(earlier, config, earlier[0].CustomerName, earlier[0].CustomerLanguage);
        }

        var customer = await Customers.CheckAsync(accounts, command.CustomerId, cancellationToken).ConfigureAwait(false);
        if (customer.IsFailure)
        {
            return customer.Error;
        }

        Currency? estimateCurrency = null;
        if (!string.IsNullOrWhiteSpace(command.EstimateCurrency))
        {
            var parsed = Currency.FromCode(command.EstimateCurrency);
            if (parsed.IsFailure)
            {
                return CommerceErrors.CurrencyUnsupported.ForField("currency");
            }

            estimateCurrency = parsed.Value;
        }

        var cart = await carts.GetForCustomerAsync(command.CustomerId, CartType.Physical, cancellationToken).ConfigureAwait(false);
        var lines = cart?.Lines.Where(l => command.LineIds is null || command.LineIds.Contains(l.Id)).ToList() ?? [];
        if (cart is null || lines.Count == 0)
        {
            return CommerceErrors.EmptyCart;
        }

        // Prices and availability right now. Anything different from what the customer saw stops the checkout;
        // the cart then shows the new prices (they become the "seen" ones) and the customer confirms again.
        var quotes = await catalog.QuoteAsync(lines.Select(CartQuotes.Request).ToList(), cancellationToken).ConfigureAwait(false);
        var changed = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var quote = quotes[i];
            if (!quote.CanBuy(lines[i].Quantity) || quote.Kind != ListingKind.PhysicalProduct)
            {
                changed++;
            }
            else if (quote.Price!.UnitWithExtras != lines[i].UnitPriceSeen)
            {
                changed++;
                cart.Reprice(lines[i].Id, quote.Price!.UnitWithExtras);
            }
        }

        if (changed > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return CommerceErrors.CartChanged(changed);
        }

        var now = clock.UtcNow;
        var checkoutId = Guid.CreateVersion7(now);
        var storeInfos = (await stores.GetManyAsync(lines.Select(l => QuoteFor(l).StoreId).Distinct().ToList(), cancellationToken).ConfigureAwait(false))
            .ToDictionary(s => s.StoreId);

        var placed = new List<OrderRequest>();
        foreach (var group in lines.Select((line, index) => (Line: line, Quote: quotes[index])).GroupBy(x => x.Quote.StoreId))
        {
            var store = storeInfos[group.Key];
            var currency = Currency.FromCode(store.CurrencyCode).Value;
            var orderLines = group.Select(x => OrderLine.Create(
                    x.Quote.ProductId,
                    x.Quote.VariantId,
                    x.Quote.Name!,
                    x.Quote.VariantLabel,
                    x.Quote.Price!.Full,
                    x.Quote.Price!.Discount,
                    x.Quote.Extras.Select(e => new OrderLineExtra(e.ExtraId, e.Name, e.Price)).ToList(),
                    x.Line.Quantity,
                    now))
                .ToList();

            var number = "SO-" + (await numbers.NextAsync(cancellationToken).ConfigureAwait(false)).ToString(CultureInfo.InvariantCulture);
            var order = OrderRequest.Place(number, checkoutId, key, command.CustomerId, customer.Value.DisplayName, customer.Value.PreferredLanguage,
                store.StoreId, store.StoreNumber, store.Name, currency, orderLines, now);
            if (order.IsFailure)
            {
                return order.Error;
            }

            if (estimateCurrency is not null)
            {
                var rate = await Estimates.RateAsync(rates, currency.Code, estimateCurrency, cancellationToken).ConfigureAwait(false);
                if (rate is not null)
                {
                    order.Value.SetEstimate(estimateCurrency, rate.Rate, rate.AsOfUtc == DateTimeOffset.MinValue ? now : rate.AsOfUtc);
                }
            }

            placed.Add(order.Value);
        }

        // Stock first (Listings, row-locked, all or none per request); if anything fails, give back what was taken.
        var reserved = new List<OrderRequest>();
        foreach (var order in placed)
        {
            var taken = await reservations.ReserveAsync(OrderStock.Lines(order), order.Number, cancellationToken).ConfigureAwait(false);
            if (taken.IsFailure)
            {
                await ReleaseAsync(reserved).ConfigureAwait(false);
                return taken.Error;
            }

            reserved.Add(order);
        }

        var saved = await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                foreach (var order in placed)
                {
                    orders.Add(order);
                }

                cart.RemoveLines(lines.Select(l => l.Id).ToList());
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false, MaxRetries = 0 },
            cancellationToken).ConfigureAwait(false);

        if (saved.IsFailure)
        {
            await ReleaseAsync(reserved).ConfigureAwait(false);
            return saved.Error;
        }

        return Respond(placed, config, customer.Value.DisplayName, customer.Value.PreferredLanguage);

        PurchaseQuote QuoteFor(CartLine line) => quotes[lines.IndexOf(line)];
    }

    private async Task ReleaseAsync(IEnumerable<OrderRequest> taken)
    {
        foreach (var order in taken)
        {
            await reservations.ReleaseAsync(OrderStock.Lines(order), order.Number, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static CheckoutResponse Respond(IReadOnlyList<OrderRequest> placed, CommerceSettings config, string customerName, string language) => new(
        placed[0].CheckoutId,
        placed.Select(o => new PlacedOrder(o.Id.Value, o.Number, o.StoreId, o.Total.Amount, o.Currency.Code, o.EstimateTotal?.Amount, o.EstimateTotal?.Currency.Code)).ToList(),
        WhatsAppLink.Build(config, language, customerName, placed.Select(o => o.Number).ToList()));
}

internal static class OrderStock
{
    public static IReadOnlyList<StockReservationLine> Lines(OrderRequest order) =>
        order.Lines.Select(l => new StockReservationLine(l.ProductId, l.VariantId, l.Quantity)).ToList();
}

/// <summary>https://wa.me/{team number}?text={template in the customer's language with name and numbers}.</summary>
internal static class WhatsAppLink
{
    public const string DefaultTemplate = "Hello, I am {name}. I would like to pay for purchase request(s) {orders}.";

    public static string Build(CommerceSettings settings, string language, string customerName, IReadOnlyList<string> numbers)
    {
        var template = settings.MessageTemplates.TryGetValue(language, out var text) ? text
            : settings.MessageTemplates.TryGetValue("en", out var english) ? english
            : DefaultTemplate;
        var message = template
            .Replace("{name}", customerName, StringComparison.Ordinal)
            .Replace("{orders}", string.Join(", ", numbers), StringComparison.Ordinal);
        var phone = new string(settings.WhatsAppNumber.Where(char.IsAsciiDigit).ToArray());
        return $"https://wa.me/{phone}?text={Uri.EscapeDataString(message)}";
    }
}
