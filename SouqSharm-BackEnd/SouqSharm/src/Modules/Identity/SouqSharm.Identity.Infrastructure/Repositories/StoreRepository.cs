using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class StoreRepository(AccountsDbContext context)
    : EfRepository<AccountsDbContext, Store, UserId>(context), IStoreRepository
{
    protected override IQueryable<Store> QueryForLoad => Set.Include(s => s.Activities);

    public Task<Store?> GetByStoreNumberAsync(StoreNumber storeNumber, CancellationToken cancellationToken = default) =>
        QueryForLoad.FirstOrDefaultAsync(s => s.StoreNumber == storeNumber, cancellationToken);

    public async Task<StoreNumber> NextStoreNumberAsync(CancellationToken cancellationToken = default)
    {
        var connection = Context.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened)
        {
            await Context.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT nextval('{AccountsDbContext.SchemaName}.{AccountsDbContext.StoreNumberSequence}')";
            command.Transaction = Context.Database.CurrentTransaction?.GetDbTransaction();

            var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return StoreNumber.FromSequence(Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            if (opened)
            {
                await Context.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }
}
