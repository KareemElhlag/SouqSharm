namespace SouqSharm.SharedKernel.Domain;

/// <summary>Entities that are hidden instead of physically deleted.</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTimeOffset? DeletedAtUtc { get; }
}
