using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public abstract partial class ModuleDbContext
{
    public async Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(entity);
        EnsureTransaction(nameof(LockForUpdateAsync));

        var entry = Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            Attach(entity);
        }

        // Lock the root table row (TPT children share its key). Key value as stored (value objects through their converter).
        var root = entry.Metadata.GetRootType();
        var (lockSql, keyProperty) = LockStatements.GetOrAdd(root, BuildLockStatement, Schema);
        var key = entry.Property(keyProperty.Name).CurrentValue;
        var converter = keyProperty.GetTypeMapping().Converter;
        var stored = key is null || converter is null ? key : converter.ConvertToProvider(key);

        await WithLockTimeoutAsync(ct => Database.ExecuteSqlRawAsync(lockSql, [stored!], ct), timeout, cancellationToken).ConfigureAwait(false);

        // A query would return the tracked instance unchanged (identity resolution): reload to see the values under the lock.
        await entry.ReloadAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        EnsureTransaction(nameof(AcquireAdvisoryLockAsync));

        // 64-bit hash of the key; transaction-scoped, released by commit or rollback.
        await WithLockTimeoutAsync(
            ct => Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))", [key], ct),
            timeout,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(entity);
        var entry = Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            Attach(entity);
        }

        await entry.ReloadAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// One atomic <c>UPDATE … SET column = column + 1 WHERE …</c> (ExecuteUpdate) for counters: no read, no lost update, no
    /// retry. It bypasses the change tracker, the interceptors (audit, ModifiedAt) and domain events, and bumps the row
    /// version, so a tracked copy of the row will conflict on its next save. Returns the number of rows updated.
    /// </summary>
    public Task<int> AtomicUpdateAsync<TEntity>(
        Expression<Func<TEntity, bool>> where,
        Action<UpdateSettersBuilder<TEntity>> setters,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(where);
        ArgumentNullException.ThrowIfNull(setters);
        return Set<TEntity>().Where(where).ExecuteUpdateAsync(setters, cancellationToken);
    }

    private async Task WithLockTimeoutAsync(Func<CancellationToken, Task<int>> statement, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        var milliseconds = (int)Math.Clamp((timeout ?? DefaultLockTimeout).TotalMilliseconds, 1, int.MaxValue);
        await Database.ExecuteSqlAsync(
            $"SELECT set_config('lock_timeout', {milliseconds.ToString(CultureInfo.InvariantCulture) + "ms"}, true)",
            cancellationToken).ConfigureAwait(false);
        try
        {
            await statement(cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.LockNotAvailable)
        {
            // The transaction is now aborted: the caller's transaction rolls back and the request answers GEN.Busy.
            throw new LockTimeoutException("The data is locked by another request.", exception);
        }

        // Only this statement waits briefly; later statements in the transaction use the server default again.
        await Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout TO DEFAULT", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <c>SELECT 1 FROM "schema"."table" WHERE "key" = {0} FOR UPDATE</c> for one root entity type, built once from the EF
    /// model (identifiers only, quoted; the key value is always a parameter), plus the key property.
    /// </summary>
    private static (string Sql, IProperty Key) BuildLockStatement(IEntityType root, string defaultSchema)
    {
        var table = root.GetTableName() ?? throw new InvalidOperationException($"{root.DisplayName()} is not mapped to a table.");
        var schema = root.GetSchema() ?? defaultSchema;
        var key = root.FindPrimaryKey()?.Properties is [var single] ? single
            : throw new InvalidOperationException($"{root.DisplayName()} needs a single-column key to be locked.");
        var column = key.GetColumnName(StoreObjectIdentifier.Table(table, schema))
            ?? throw new InvalidOperationException($"{root.DisplayName()}.{key.Name} has no column.");
        var sql = string.Join(
            ' ',
            "SELECT 1 FROM",
            Quote(schema) + "." + Quote(table),
            "WHERE",
            Quote(column),
            "= {0} FOR UPDATE");
        return (sql, key);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private void EnsureTransaction(string operation)
    {
        if (_currentTransaction is null)
        {
            throw new InvalidOperationException(
                $"{operation} needs an open transaction (run it inside ExecuteInTransactionAsync): a lock outside a transaction is released immediately.");
        }
    }
}
