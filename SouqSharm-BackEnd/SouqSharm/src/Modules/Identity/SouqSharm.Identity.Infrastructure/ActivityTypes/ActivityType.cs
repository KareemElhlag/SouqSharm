using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.ActivityTypes;

/// <summary>
/// Reference data row (identity.activity_types): which activities a store can add, and whether an admin must approve them.
/// Not a domain aggregate — managed by seed/migrations now, by an admin screen later.
/// </summary>
internal sealed class ActivityType
{
    public required ActivityCode Code { get; init; }

    public required LocalizedText Name { get; set; }

    public bool RequiresApproval { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }
}
