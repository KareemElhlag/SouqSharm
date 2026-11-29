using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Sessions;

public readonly record struct SessionId(Guid Value) : IStronglyTypedId<Guid>
{
    public static SessionId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
