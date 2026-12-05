using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Listings.Domain.Products;

public readonly record struct ProductId(Guid Value) : IStronglyTypedId<Guid>
{
    public static ProductId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

public readonly record struct ProductCategoryId(Guid Value) : IStronglyTypedId<Guid>
{
    public static ProductCategoryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
