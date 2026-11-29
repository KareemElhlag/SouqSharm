using PhoneNumbers;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Results;
using DomainPhoneNumber = SouqSharm.Identity.Domain.ValueObjects.PhoneNumber;

namespace SouqSharm.Identity.Infrastructure.Phones;

/// <summary>
/// Google's libphonenumber: checks the number really exists in its country's numbering plan (length, prefixes),
/// accepts any country, and reads numbers without a country code as Egyptian ("01001234567" → "+201001234567").
/// </summary>
internal sealed class LibPhoneNumberParser : IPhoneNumberParser
{
    public const string DefaultRegion = "EG";

    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    public Result<DomainPhoneNumber> Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 32)
        {
            return Result.Failure<DomainPhoneNumber>(ValueObjectErrors.InvalidPhone);
        }

        var text = input.Trim();
        if (text.StartsWith("00", StringComparison.Ordinal))
        {
            text = "+" + text[2..];
        }

        try
        {
            var parsed = Util.Parse(text, DefaultRegion);
            if (!Util.IsValidNumber(parsed))
            {
                return Result.Failure<DomainPhoneNumber>(ValueObjectErrors.InvalidPhone);
            }

            return DomainPhoneNumber.Create(Util.Format(parsed, PhoneNumberFormat.E164));
        }
        catch (NumberParseException)
        {
            return Result.Failure<DomainPhoneNumber>(ValueObjectErrors.InvalidPhone);
        }
    }
}
