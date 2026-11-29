namespace SouqSharm.SharedKernel.Domain;

/// <summary>Lets infrastructure collect and dispatch events after saving.</summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
