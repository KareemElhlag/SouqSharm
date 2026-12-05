using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Stores.Domain.Stores;

/// <summary>Id of a store (the vendor). Independent of any user account (decision 1).</summary>
public readonly record struct StoreId(Guid Value) : IStronglyTypedId<Guid>
{
    public static StoreId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
