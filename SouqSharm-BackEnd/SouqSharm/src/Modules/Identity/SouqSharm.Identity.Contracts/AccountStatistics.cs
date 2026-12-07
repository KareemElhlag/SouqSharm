namespace SouqSharm.Identity.Contracts;

/// <summary>New customer and merchant accounts since a moment (team dashboard).</summary>
public sealed record RegistrationCounts(int Individuals, int Merchants);

/// <summary>Account numbers for the dashboards (counts only, no personal data).</summary>
public interface IAccountStatistics
{
    Task<RegistrationCounts> RegistrationsSinceAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken = default);
}
