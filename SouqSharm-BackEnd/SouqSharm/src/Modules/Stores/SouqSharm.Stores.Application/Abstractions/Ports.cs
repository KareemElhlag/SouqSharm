using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Abstractions;

/// <summary>The Stores module's unit of work (schema stores).</summary>
public interface IStoresUnitOfWork : IUnitOfWork;

public interface IStoreRepository : IRepository<Store, StoreId>
{
    /// <summary>The store whose owner is <paramref name="userId"/>, with its members, revisions and status log.</summary>
    Task<Store?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>True when the account already owns a store (one merchant, one store; the unique index backs it).</summary>
    Task<bool> IsOwnerAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Store>> ListByIdsAsync(IReadOnlyCollection<StoreId> ids, CancellationToken cancellationToken = default);
}

public interface IStoreCategoryRepository : IRepository<StoreCategory, StoreCategoryId>;

/// <summary>Next store number from a database sequence (never MAX + 1).</summary>
public interface IStoreNumberSequence
{
    Task<long> NextAsync(CancellationToken cancellationToken = default);
}
