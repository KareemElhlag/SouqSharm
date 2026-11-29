using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Write-side repository for one aggregate root — deliberately small: load by id, add, remove.
/// Each aggregate gets its own interface extending this (e.g. IStoreRepository) with exactly the extra
/// methods its use cases need. Reads for screens/lists go through query handlers, not repositories.
/// Generic base implementation: SharedKernel.Infrastructure EfRepository (adapted from NexusCore's IGenericRepository,
/// restricted to aggregates and without exposing IQueryable).
/// </summary>
public interface IRepository<TAggregate, TId>
    where TAggregate : AggregateRoot<TId>
    where TId : notnull
{
    Task<TAggregate?> GetByIdAsync(TId id, CancellationToken cancellationToken = default);

    void Add(TAggregate aggregate);

    /// <summary>Soft delete when the aggregate implements ISoftDeletable (interceptor).</summary>
    void Remove(TAggregate aggregate);
}
