using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Stores;

/// <summary>
/// One activity of a store (table identity.store_activities, key = store id + code).
/// The activity's own profile (e.g. hotel stars) lives in that activity's module;
/// this entity only tracks whether the profile is complete and the approval status.
/// </summary>
public sealed class StoreActivity : Entity<ActivityCode>
{
    private StoreActivity(ActivityCode code, DateTimeOffset now)
        : base(code)
    {
        Status = ActivityStatus.Draft;
        AddedAtUtc = now;
    }

    /// <summary>Required by EF Core.</summary>
    private StoreActivity()
    {
    }

    public ActivityCode Code => Id;

    public ActivityStatus Status { get; private set; }

    public bool ProfileCompleted { get; private set; }

    public DateTimeOffset AddedAtUtc { get; private set; }

    public DateTimeOffset? SubmittedAtUtc { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public string? RejectionReason { get; private set; }

    internal static StoreActivity Create(ActivityCode code, DateTimeOffset now) => new(code, now);

    internal void MarkProfileCompleted() => ProfileCompleted = true;

    internal void Submit(DateTimeOffset now)
    {
        Status = ActivityStatus.PendingApproval;
        SubmittedAtUtc = now;
        RejectionReason = null;
    }

    internal void Activate(DateTimeOffset now)
    {
        Status = ActivityStatus.Active;
        ApprovedAtUtc = now;
        RejectionReason = null;
    }

    internal void Reject(string reason)
    {
        Status = ActivityStatus.Rejected;
        RejectionReason = reason;
    }

    internal void ReturnToDraft() => Status = ActivityStatus.Draft;
}
