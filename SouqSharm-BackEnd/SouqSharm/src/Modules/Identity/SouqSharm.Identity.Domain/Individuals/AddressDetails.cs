using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Individuals;

/// <summary>Input for creating or updating an address (e.g. "Home", "Work").</summary>
public sealed record AddressDetails(
    string Label,
    string City,
    string Area,
    string Street,
    string? Building,
    double? Latitude,
    double? Longitude)
{
    public const int MaxTextLength = 200;

    internal Result Validate()
    {
        string?[] required = [Label, City, Area, Street];
        if (required.Any(value => string.IsNullOrWhiteSpace(value) || value.Trim().Length > MaxTextLength)
            || Building?.Trim().Length > MaxTextLength
            || Latitude is < -90 or > 90
            || Longitude is < -180 or > 180
            || Latitude.HasValue != Longitude.HasValue)
        {
            return IndividualErrors.InvalidAddress;
        }

        return Result.Success();
    }
}
