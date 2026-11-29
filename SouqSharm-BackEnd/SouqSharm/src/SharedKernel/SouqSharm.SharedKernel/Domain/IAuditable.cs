namespace SouqSharm.SharedKernel.Domain;

/// <summary>Audit columns filled automatically by infrastructure on save.</summary>
public interface IAuditable
{
    DateTimeOffset CreatedAtUtc { get; }

    Guid? CreatedBy { get; }

    DateTimeOffset? ModifiedAtUtc { get; }

    Guid? ModifiedBy { get; }
}
