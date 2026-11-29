using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence.Converters;

/// <summary>Stores <see cref="Currency"/> as its ISO code (char(3)).</summary>
public sealed class CurrencyConverter() : ValueConverter<Currency, string>(
    currency => currency.Code,
    code => FromCode(code))
{
    private static Currency FromCode(string code)
    {
        var result = Currency.FromCode(code);
        return result.IsSuccess ? result.Value : throw new InvalidOperationException($"Stored currency '{code}' is not supported.");
    }
}
