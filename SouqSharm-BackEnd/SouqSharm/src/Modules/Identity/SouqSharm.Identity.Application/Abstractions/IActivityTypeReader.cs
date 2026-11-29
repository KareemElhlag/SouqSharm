using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>Reference data: the activity types a store may add (retail, restaurant, ...).</summary>
public interface IActivityTypeReader
{
    /// <summary>Null when the code is unknown or disabled.</summary>
    Task<ActivityTypeInfo?> GetActiveAsync(ActivityCode code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ActivityTypeInfo>> ListActiveAsync(CancellationToken cancellationToken = default);
}

public sealed record ActivityTypeInfo(ActivityCode Code, LocalizedText Name, bool RequiresApproval);
