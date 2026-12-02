using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence.Converters;

/// <summary>Stores <see cref="LanguageCode"/> as its ISO code ("ar", "en"…). Any well-formed code reads back.</summary>
public sealed class LanguageCodeConverter() : ValueConverter<LanguageCode, string>(
    language => language.Code,
    code => FromCode(code))
{
    private static LanguageCode FromCode(string code) =>
        LanguageCode.TryParse(code, out var language) ? language : throw new InvalidOperationException($"Stored language '{code}' is not a language code.");
}
