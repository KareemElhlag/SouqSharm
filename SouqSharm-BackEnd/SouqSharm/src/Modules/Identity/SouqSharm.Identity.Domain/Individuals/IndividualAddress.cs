using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Individuals;

/// <summary>A saved delivery/service address of an individual (table identity.individual_addresses).</summary>
public sealed class IndividualAddress : Entity<Guid>
{
    private IndividualAddress(Guid id, AddressDetails details, bool isDefault)
        : base(id)
    {
        Label = City = Area = Street = string.Empty;
        Apply(details);
        IsDefault = isDefault;
    }

    /// <summary>Required by EF Core.</summary>
    private IndividualAddress()
    {
        Label = City = Area = Street = string.Empty;
    }

    public string Label { get; private set; }

    public string City { get; private set; }

    public string Area { get; private set; }

    public string Street { get; private set; }

    public string? Building { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    public bool IsDefault { get; private set; }

    internal static Result<IndividualAddress> Create(AddressDetails details, bool isDefault)
    {
        var validation = details.Validate();
        if (validation.IsFailure)
        {
            return Result.Failure<IndividualAddress>(validation.Error);
        }

        return new IndividualAddress(Guid.CreateVersion7(), details, isDefault);
    }

    internal Result Update(AddressDetails details)
    {
        var validation = details.Validate();
        if (validation.IsFailure)
        {
            return validation;
        }

        Apply(details);
        return Result.Success();
    }

    internal void SetDefault(bool isDefault) => IsDefault = isDefault;

    private void Apply(AddressDetails details)
    {
        Label = details.Label.Trim();
        City = details.City.Trim();
        Area = details.Area.Trim();
        Street = details.Street.Trim();
        Building = string.IsNullOrWhiteSpace(details.Building) ? null : details.Building.Trim();
        Latitude = details.Latitude;
        Longitude = details.Longitude;
    }
}
