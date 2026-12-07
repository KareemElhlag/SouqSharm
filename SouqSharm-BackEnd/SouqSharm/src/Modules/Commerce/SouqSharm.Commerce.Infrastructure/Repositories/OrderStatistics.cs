using Microsoft.EntityFrameworkCore;
using SouqSharm.Commerce.Contracts;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Commerce.Infrastructure.Persistence;

namespace SouqSharm.Commerce.Infrastructure.Repositories;

/// <summary>Dashboard counts on the (status, created_at) and (store_id, created_at) indexes.</summary>
internal sealed class OrderStatistics(CommerceDbContext context) : IOrderStatistics
{
    public Task<int> RequestedAsync(CancellationToken cancellationToken = default) =>
        context.Orders.AsNoTracking().CountAsync(o => o.Status == OrderStatus.Requested, cancellationToken);

    public Task<int> RequestedForStoreAsync(Guid storeId, CancellationToken cancellationToken = default) =>
        context.Orders.AsNoTracking().CountAsync(o => o.StoreId == storeId && o.Status == OrderStatus.Requested, cancellationToken);
}
