using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;
using SouqSharm.Stores.Infrastructure.Persistence;

namespace SouqSharm.Stores.Infrastructure.Repositories;

internal sealed class StoreRepository(StoresDbContext context)
    : EfRepository<StoresDbContext, Store, StoreId>(context), IStoreRepository
{
    protected override IQueryable<Store> QueryForLoad => Set
        .Include(s => s.Members)
        .Include(s => s.ProfileRevisions)
        .Include(s => s.StatusHistory)
        .Include(s => s.Media)
        .AsSplitQuery();

    public Task<Store?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        QueryForLoad.FirstOrDefaultAsync(s => s.Members.Any(m => m.UserId == userId && m.Role == StoreRole.Owner), cancellationToken);

    public Task<bool> IsOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Set.AnyAsync(s => s.Members.Any(m => m.UserId == userId), cancellationToken);

    public async Task<IReadOnlyList<Store>> ListByIdsAsync(IReadOnlyCollection<StoreId> ids, CancellationToken cancellationToken = default) =>
        await QueryForLoad.Where(s => ids.Contains(s.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
}

internal sealed class StoreCategoryRepository(StoresDbContext context)
    : EfRepository<StoresDbContext, StoreCategory, StoreCategoryId>(context), IStoreCategoryRepository;

internal sealed class StoreNumberSequence(StoresDbContext context) : IStoreNumberSequence
{
    public Task<long> NextAsync(CancellationToken cancellationToken = default) =>
        DbSequence.NextAsync(context, StoresDbContext.SchemaName, StoresDbContext.StoreNumberSequence, cancellationToken);
}
