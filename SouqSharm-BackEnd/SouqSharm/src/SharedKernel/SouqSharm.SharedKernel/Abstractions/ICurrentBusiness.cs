namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// The business (company) the current request acts for. A user can belong to several businesses,
/// so this is chosen per request (e.g. from a header or claim) — implemented in Hosting after authentication.
/// </summary>
public interface ICurrentBusiness
{
    Guid? BusinessId { get; }

    bool HasBusiness => BusinessId.HasValue;
}
