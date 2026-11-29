using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Abstractions;

public interface IStoreRepository : IRepository<Store, UserId>
{
    Task<Store?> GetByStoreNumberAsync(StoreNumber storeNumber, CancellationToken cancellationToken = default);

    /// <summary>Next number from the database sequence (unique even under concurrency; gaps are allowed).</summary>
    Task<StoreNumber> NextStoreNumberAsync(CancellationToken cancellationToken = default);
}
