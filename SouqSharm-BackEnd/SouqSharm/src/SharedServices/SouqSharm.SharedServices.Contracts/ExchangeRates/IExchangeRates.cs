using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedServices.Contracts.ExchangeRates;

/// <summary>
/// Exchange rates for price estimates only (decision 10): prices and payment stay in the store currency.
/// Implementations cache (e.g. one hour) and answer null when the provider is down — callers then show the price
/// without an estimate and never block a purchase. No provider is chosen yet, so nothing implements or uses this and
/// the estimate is off (cart, checkout and orders show the store currency only).
/// </summary>
public interface IExchangeRates
{
    /// <summary>How many <paramref name="to"/> one unit of <paramref name="from"/> buys, with the time of the rate.</summary>
    Task<ExchangeRate?> GetAsync(Currency from, Currency to, CancellationToken cancellationToken = default);
}

public sealed record ExchangeRate(decimal Rate, DateTimeOffset AsOfUtc);
