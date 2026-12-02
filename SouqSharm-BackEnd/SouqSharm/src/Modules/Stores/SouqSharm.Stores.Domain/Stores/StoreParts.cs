using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Stores.Domain.Stores;

/// <summary>One status change of a store: from, to, why, who, when (decision 3). Append-only.</summary>
public sealed class StoreStatusChange : Entity<Guid>
{
    internal StoreStatusChange(StoreStatus from, StoreStatus to, string? reason, Guid actorId, DateTimeOffset atUtc)
        : base(Guid.CreateVersion7(atUtc))
    {
        From = from;
        To = to;
        Reason = reason;
        ActorId = actorId;
        AtUtc = atUtc;
    }

    /// <summary>Required by EF Core.</summary>
    private StoreStatusChange()
    {
    }

    public StoreStatus From { get; private set; }

    public StoreStatus To { get; private set; }

    public string? Reason { get; private set; }

    public Guid ActorId { get; private set; }

    public DateTimeOffset AtUtc { get; private set; }
}

/// <summary>A user account linked to the store (decision 1). v1: one Owner; the role leaves room for staff later.</summary>
public sealed class StoreMembership : Entity<Guid>
{
    internal StoreMembership(Guid userId, StoreRole role, Guid linkedBy, DateTimeOffset linkedAtUtc)
        : base(Guid.CreateVersion7(linkedAtUtc))
    {
        UserId = userId;
        Role = role;
        LinkedBy = linkedBy;
        LinkedAtUtc = linkedAtUtc;
    }

    /// <summary>Required by EF Core.</summary>
    private StoreMembership()
    {
    }

    /// <summary>Id of the Identity user (merchant). Stores never references Identity types.</summary>
    public Guid UserId { get; private set; }

    public StoreRole Role { get; private set; }

    public Guid LinkedBy { get; private set; }

    public DateTimeOffset LinkedAtUtc { get; private set; }
}

/// <summary>A proposed profile and its review. The approved profile stays visible while a revision waits (decision 7).</summary>
public sealed class ProfileRevision : Entity<Guid>
{
    internal ProfileRevision(StoreProfile proposed, Guid submittedBy, DateTimeOffset now)
        : base(Guid.CreateVersion7(now))
    {
        Proposed = proposed;
        SubmittedBy = submittedBy;
        Approval = Approval.Submit(now);
    }

    /// <summary>Required by EF Core.</summary>
    private ProfileRevision()
    {
        Proposed = null!;
        Approval = null!;
    }

    public StoreProfile Proposed { get; private set; }

    public Guid SubmittedBy { get; private set; }

    public Approval Approval { get; private set; }

    internal void Decide(Approval decided, StoreProfile? final)
    {
        Approval = decided;
        if (final is not null)
        {
            Proposed = final;
        }
    }
}

public enum StoreMediaRole
{
    Logo = 1,
    Cover = 2,
    Gallery = 3,
}

/// <summary>
/// A photo of the store with its role. Like any content it waits for the team's approval before customers see it;
/// changing an approved photo sends it back to Pending.
/// </summary>
public sealed class StoreMedia : Entity<Guid>
{
    internal StoreMedia(MediaItem item, StoreMediaRole role, DateTimeOffset addedAtUtc)
        : base(Guid.CreateVersion7(addedAtUtc))
    {
        Item = item;
        Role = role;
        AddedAtUtc = addedAtUtc;
        Approval = Approval.Submit(addedAtUtc);
    }

    /// <summary>Required by EF Core.</summary>
    private StoreMedia()
    {
        Item = null!;
        Approval = null!;
    }

    public MediaItem Item { get; private set; }

    public StoreMediaRole Role { get; private set; }

    public DateTimeOffset AddedAtUtc { get; private set; }

    public Approval Approval { get; private set; }

    internal void Replace(MediaItem item, DateTimeOffset now)
    {
        Item = item;
        Approval = Approval.Submit(now);
    }

    internal void Decide(Approval decided) => Approval = decided;
}
