namespace SouqSharm.Identity.Domain.Stores;

/// <summary>Editable store information (after registration).</summary>
public sealed record StoreDetails(
    string? CommercialRegistrationNo,
    string? TaxNumber,
    string? City,
    string? Address,
    double? Latitude,
    double? Longitude,
    string? LogoFileKey,
    string? CoverFileKey);
