using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.ExchangeRates;

namespace SouqSharm.Commerce.Application.Carts;

/// <summary>POST /api/cart/lines. Physical products only; the item must be buyable now (Q14).</summary>
public sealed record AddToCartCommand(Guid CustomerId, Guid ProductId, Guid? VariantId, IReadOnlyList<Guid>? ExtraIds, int Quantity) : ICommand<Guid>;

/// <summary>PUT /api/cart/lines/{lineId}.</summary>
public sealed record ChangeCartLineCommand(Guid CustomerId, Guid LineId, int Quantity) : ICommand;

/// <summary>DELETE /api/cart/lines/{lineId}.</summary>
public sealed record RemoveCartLineCommand(Guid CustomerId, Guid LineId) : ICommand;

/// <summary>GET /api/cart?currency=USD: lines with today's prices and flags, totals per store, estimates.</summary>
public sealed record GetCartQuery(Guid CustomerId, string? EstimateCurrency) : IQuery<CartView>;

public sealed record CartView(IReadOnlyList<CartLineView> Lines, IReadOnlyList<CartStoreTotal> Stores);

/// <param name="PriceChanged">The current price differs from the one the customer saw.</param>
/// <param name="Block">Why the line cannot be bought now (null = it can).</param>
public sealed record CartLineView(
    Guid LineId,
    Guid ProductId,
    Guid? VariantId,
    Guid StoreId,
    IReadOnlyDictionary<string, string>? Name,
    string? VariantLabel,
    IReadOnlyList<string> Extras,
    int Quantity,
    decimal UnitPriceSeen,
    decimal? UnitPriceNow,
    decimal? UnitDiscount,
    string Currency,
    bool PriceChanged,
    string? Block);

/// <summary>Total of one store in its currency (each store becomes its own purchase request), with an estimate.</summary>
public sealed record CartStoreTotal(Guid StoreId, decimal Total, string Currency, decimal? Estimate, string? EstimateCurrency);

internal static class CartQuotes
{
    public static PurchaseLineRequest Request(CartLine line) => new(line.ProductId, line.VariantId, line.ExtraIds, line.Quantity);

    public static string? BlockOf(PurchaseQuote quote, int quantity) =>
        quote.Block?.ToString() ?? (quote.CanBuy(quantity) ? null : nameof(PurchaseBlock.OutOfStock));
}

internal sealed class AddToCartHandler(
    IAccountDirectory accounts,
    IListingCatalog catalog,
    ICartRepository carts,
    ICommerceUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<AddToCartCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AddToCartCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var customer = await Customers.CheckAsync(accounts, command.CustomerId, cancellationToken).ConfigureAwait(false);
        if (customer.IsFailure)
        {
            return customer.Error;
        }

        var extras = command.ExtraIds ?? [];
        var cart = await carts.GetForCustomerAsync(command.CustomerId, CartType.Physical, cancellationToken).ConfigureAwait(false);
        var isNew = cart is null;
        cart ??= Cart.Open(command.CustomerId);

        var wanted = cart.QuantityOf(command.ProductId, command.VariantId, extras) + Math.Max(command.Quantity, 1);
        var quote = (await catalog.QuoteAsync([new PurchaseLineRequest(command.ProductId, command.VariantId, extras, wanted)], cancellationToken).ConfigureAwait(false)).Single();
        if (quote.Kind != ListingKind.PhysicalProduct)
        {
            return CommerceErrors.NotPhysical;
        }

        var block = CartQuotes.BlockOf(quote, wanted);
        if (block is not null)
        {
            return CommerceErrors.NotAvailable(block);
        }

        var added = cart.Add(command.ProductId, command.VariantId, extras, quote.StoreId, quote.Price!.UnitWithExtras, command.Quantity, clock.UtcNow);
        if (added.IsFailure)
        {
            return added;
        }

        if (isNew)
        {
            // Two first adds at once: the unique (customer, type) index answers 409 and the client retries.
            carts.Add(cart);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added;
    }
}

internal sealed class ChangeCartLineHandler(
    IListingCatalog catalog,
    ICartRepository carts,
    ICommerceUnitOfWork unitOfWork) : ICommandHandler<ChangeCartLineCommand>
{
    public async Task<Result> HandleAsync(ChangeCartLineCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var cart = await carts.GetForCustomerAsync(command.CustomerId, CartType.Physical, cancellationToken).ConfigureAwait(false);
        var line = cart?.Lines.FirstOrDefault(l => l.Id == command.LineId);
        if (cart is null || line is null)
        {
            return CommerceErrors.LineNotFound;
        }

        var quote = (await catalog.QuoteAsync([CartQuotes.Request(line) with { Quantity = command.Quantity }], cancellationToken).ConfigureAwait(false)).Single();
        var block = CartQuotes.BlockOf(quote, command.Quantity);
        if (block is not null)
        {
            return CommerceErrors.NotAvailable(block);
        }

        var changed = cart.ChangeQuantity(command.LineId, command.Quantity, quote.Price!.UnitWithExtras);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class RemoveCartLineHandler(ICartRepository carts, ICommerceUnitOfWork unitOfWork) : ICommandHandler<RemoveCartLineCommand>
{
    public async Task<Result> HandleAsync(RemoveCartLineCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var cart = await carts.GetForCustomerAsync(command.CustomerId, CartType.Physical, cancellationToken).ConfigureAwait(false);
        if (cart is null)
        {
            return CommerceErrors.LineNotFound;
        }

        var removed = cart.Remove(command.LineId);
        if (removed.IsFailure)
        {
            return removed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class GetCartHandler(
    IListingCatalog catalog,
    ICartRepository carts,
    IExchangeRates rates) : IQueryHandler<GetCartQuery, CartView>
{
    public async Task<Result<CartView>> HandleAsync(GetCartQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Currency? estimateCurrency = null;
        if (!string.IsNullOrWhiteSpace(query.EstimateCurrency))
        {
            var parsed = Currency.FromCode(query.EstimateCurrency);
            if (parsed.IsFailure)
            {
                return CommerceErrors.CurrencyUnsupported.ForField("currency");
            }

            estimateCurrency = parsed.Value;
        }

        var cart = await carts.GetForCustomerAsync(query.CustomerId, CartType.Physical, cancellationToken).ConfigureAwait(false);
        if (cart is null || cart.Lines.Count == 0)
        {
            return new CartView([], []);
        }

        var quotes = await catalog.QuoteAsync(cart.Lines.Select(CartQuotes.Request).ToList(), cancellationToken).ConfigureAwait(false);
        var lines = cart.Lines.Zip(quotes, (line, quote) => new CartLineView(
            line.Id,
            line.ProductId,
            line.VariantId,
            line.StoreId,
            quote.Name?.Values.ToDictionary(p => p.Key.ToIsoCode(), p => p.Value),
            quote.VariantLabel,
            quote.Extras.Select(e => e.Name.Get(LanguageCode.English)).ToList(),
            line.Quantity,
            line.UnitPriceSeen.Amount,
            quote.Price?.UnitWithExtras.Amount,
            quote.Price?.Discount.Amount,
            line.UnitPriceSeen.Currency.Code,
            quote.Price is not null && quote.Price.UnitWithExtras != line.UnitPriceSeen,
            CartQuotes.BlockOf(quote, line.Quantity))).ToList();

        var stores = new List<CartStoreTotal>();
        foreach (var group in lines.Where(l => l.Block is null && l.UnitPriceNow is not null).GroupBy(l => (l.StoreId, l.Currency)))
        {
            var total = group.Sum(l => l.UnitPriceNow!.Value * l.Quantity);
            decimal? estimate = null;
            if (estimateCurrency is not null)
            {
                var rate = await Estimates.RateAsync(rates, group.Key.Currency, estimateCurrency, cancellationToken).ConfigureAwait(false);
                estimate = rate is null ? null : decimal.Round(total * rate.Rate, estimateCurrency.DecimalPlaces, MidpointRounding.AwayFromZero);
            }

            stores.Add(new CartStoreTotal(group.Key.StoreId, total, group.Key.Currency, estimate, estimate is null ? null : estimateCurrency!.Code));
        }

        return new CartView(lines, stores);
    }
}

/// <summary>Display estimates; a missing rate or a failing provider gives no estimate, never an error.</summary>
internal static class Estimates
{
    public static async Task<ExchangeRate?> RateAsync(IExchangeRates rates, string fromCode, Currency to, CancellationToken cancellationToken)
    {
        var from = Currency.FromCode(fromCode);
        if (from.IsFailure)
        {
            return null;
        }

        if (from.Value == to)
        {
            return new ExchangeRate(1m, DateTimeOffset.MinValue);
        }

        try
        {
            return await rates.GetAsync(from.Value, to, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TimeoutException)
        {
            return null;
        }
    }
}
