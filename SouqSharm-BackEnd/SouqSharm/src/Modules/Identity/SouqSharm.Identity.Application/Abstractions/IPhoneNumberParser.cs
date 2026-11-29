using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>
/// Turns what the user typed ("010 0123 4567", "+20 100…", "00966…") into a real, valid number in E.164.
/// Numbers without a country code are read as Egyptian (default region).
/// </summary>
public interface IPhoneNumberParser
{
    Result<PhoneNumber> Parse(string? input);
}
