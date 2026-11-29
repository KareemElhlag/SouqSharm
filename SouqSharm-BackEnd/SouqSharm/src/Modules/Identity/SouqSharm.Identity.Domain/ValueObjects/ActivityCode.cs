using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

/// <summary>
/// Key of an activity type (e.g. "retail", "hotel", "car-rental"). The list of valid codes is data
/// (identity.activity_types), so the application checks existence; the domain only checks the format.
/// </summary>
public sealed partial class ActivityCode : ValueObject
{
    private ActivityCode(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<ActivityCode> Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || !Pattern().IsMatch(normalized))
        {
            return ValueObjectErrors.InvalidActivityCode;
        }

        return new ActivityCode(normalized);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    [GeneratedRegex(@"^[a-z][a-z0-9-]{1,49}$")]
    private static partial Regex Pattern();
}
