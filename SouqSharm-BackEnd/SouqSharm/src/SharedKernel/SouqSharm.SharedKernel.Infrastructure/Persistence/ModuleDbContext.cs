using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Persistence.Converters;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Base class for every module's DbContext: its own PostgreSQL schema, entity configurations picked up from the module
/// assembly, shared conventions (row versions, value objects), soft-delete filters applied last, and the module's
/// <see cref="IUnitOfWork"/>: transactions with bounded retries, row locks, advisory locks and atomic updates.
/// Concurrency guide: docs/build/12-concurrency-and-transactions.md.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options), IUnitOfWork
{
    /// <summary>Lock wait used when the caller does not pass one: short, so a held lock never blocks a request for long.</summary>
    public static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromSeconds(2);

    private static readonly TransactionOptions DefaultOptions = new();
    private static readonly ConcurrentDictionary<IEntityType, (string Sql, IProperty Key)> LockStatements = new();
    private readonly List<Func<CancellationToken, Task>> _postCommitActions = [];
    private IDbContextTransaction? _currentTransaction;
    private TransactionIsolation _currentIsolation;

    /// <summary>True while <see cref="ExecuteInTransactionAsync{TResult}(Func{CancellationToken, Task{TResult}}, TransactionOptions?, CancellationToken)"/> is running.</summary>
    public bool HasActiveTransaction => _currentTransaction is not null;

    /// <summary>Database schema owned by the module, e.g. "marketplace". No other module writes to it.</summary>
    protected abstract string Schema { get; }

    public Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionIsolation isolation,
        CancellationToken cancellationToken = default) =>
        ExecuteInTransactionAsync(operation, new TransactionOptions { Isolation = isolation }, cancellationToken);

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        options ??= DefaultOptions;

        // Nested call: join the outer transaction (the outer options apply). Isolation cannot be raised once it is open.
        if (_currentTransaction is not null)
        {
            if (options.Isolation > _currentIsolation)
            {
                throw new InvalidOperationException(
                    $"Cannot raise isolation from {_currentIsolation} to {options.Isolation} inside an open transaction; start the outer transaction with {options.Isolation}.");
            }

            return await operation(cancellationToken).ConfigureAwait(false);
        }

        var maxRetries = Math.Max(0, options.MaxRetries ?? Settings.MaxRetries);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var (value, committed) = await RunOnceAsync(operation, options, cancellationToken).ConfigureAwait(false);
                if (committed)
                {
                    await RunPostCommitActionsAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    _postCommitActions.Clear();
                }

                return value;
            }
            catch (Exception exception) when (Classify(exception) is not Failure.None)
            {
                _postCommitActions.Clear();
                var failure = Classify(exception);
                if (failure == Failure.Conflict && options.RetryOnConflict && attempt < maxRetries)
                {
                    // Jittered backoff: parallel losers do not collide again on the same tick.
                    await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(10, 60) * (attempt + 1)), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var error = failure switch
                {
                    Failure.Unique => FindUniqueError(((UniqueConstraintException)exception).ConstraintName) ?? new Error(SharedKernelErrorCodes.General.Duplicate),
                    Failure.LockTimeout => new Error(SharedKernelErrorCodes.General.Busy),
                    _ => options.ConflictError ?? new Error(SharedKernelErrorCodes.General.Conflict),
                };

                if (ResultFailure.TryCreate(error, out TResult failed))
                {
                    return failed;
                }

                throw failure == Failure.Conflict && exception is not ConcurrencyConflictException
                    ? new ConcurrencyConflictException("The data was changed by another request.", exception)
                    : exception;
            }
        }
    }

    /// <summary>
    /// All save overloads end here: concurrency losses become <see cref="ConcurrencyConflictException"/>,
    /// unique violations <see cref="UniqueConstraintException"/> (provider-free exceptions for the application).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (this is IJoinsAmbientTransaction
            && _currentTransaction is null
            && Database.CurrentTransaction is null
            && Database.GetDbConnection().State == ConnectionState.Closed
            && TryGetAppService<AmbientTransaction>() is { Transaction: { Connection: { } sharedConnection } shared } ambient
            && !ReferenceEquals(ambient.Owner, this))
        {
            return await SaveInAmbientTransactionAsync(ambient, sharedConnection, shared, acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }

        return await SaveTranslatedAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// One save on the ambient transaction's connection, inside that transaction: it commits or rolls back with the
    /// module that opened it. The context goes back to its own connection afterwards.
    /// </summary>
    private async Task<int> SaveInAmbientTransactionAsync(
        AmbientTransaction ambient,
        System.Data.Common.DbConnection sharedConnection,
        System.Data.Common.DbTransaction shared,
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken)
    {
        var own = Database.GetDbConnection();
        Database.SetDbConnection(sharedConnection, contextOwnsConnection: false);
        try
        {
            await Database.UseTransactionAsync(shared, cancellationToken).ConfigureAwait(false);
            ambient.Joined(this);
            return await SaveTranslatedAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await Database.UseTransactionAsync(null, CancellationToken.None).ConfigureAwait(false);
            Database.SetDbConnection(own, contextOwnsConnection: false);
        }
    }

    private async Task<int> SaveTranslatedAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConcurrencyConflictException("The data was changed by another request.", exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres)
        {
            throw new UniqueConstraintException(
                postgres.ConstraintName ?? string.Empty,
                $"Unique constraint '{postgres.ConstraintName}' was violated.",
                exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable })
        {
            throw new LockTimeoutException("The data is locked by another request.", exception);
        }
        catch (RetryLimitExceededException exception) when (IsRaceLoss(exception.InnerException))
        {
            // Serialization failures/deadlocks retried by the execution strategy until the limit: a lost race.
            throw new ConcurrencyConflictException("The data was changed by other requests too many times.", exception);
        }
    }

    public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_currentTransaction is null)
        {
            throw new InvalidOperationException("No transaction is open: run the side effect directly after SaveChangesAsync.");
        }

        _postCommitActions.Add(action);
    }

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

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);

        // The shared audit trail: mapped everywhere (same-transaction auditing), created only by AuditDbContext.
        modelBuilder.ApplyConfiguration(new AuditEntryConfiguration(ownsTable: this is AuditDbContext));
        ConfigureModel(modelBuilder);
        modelBuilder.ApplyRowVersions();
        modelBuilder.ApplySoftDeleteQueryFilters();
    }

    /// <summary>Optional extra model configuration (prefer IEntityTypeConfiguration classes).</summary>
    protected virtual void ConfigureModel(ModelBuilder modelBuilder)
    {
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Money and quantities: enough for 4 decimals without silent rounding by the database.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);

        // Shared value objects are columns, never tables: Currency → ISO code, LocalizedText → jsonb.
        configurationBuilder.Properties<Currency>().HaveConversion<CurrencyConverter>().HaveMaxLength(3);
        configurationBuilder.Properties<LanguageCode>().HaveConversion<LanguageCodeConverter>().HaveMaxLength(10);
        configurationBuilder.Properties<LocalizedText>().HaveConversion<LocalizedTextConverter>().HaveColumnType("jsonb");

        // Domain events live in memory only.
        configurationBuilder.IgnoreAny<IDomainEvent>();
    }

    private PersistenceSettings Settings => TryGetAppService<PersistenceSettings>() ?? PersistenceSettings.Default;

    private async Task<(TResult Value, bool Committed)> RunOnceAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions options,
        CancellationToken cancellationToken)
    {
        var committed = false;
        var strategy = Database.CreateExecutionStrategy();

        // The execution strategy re-runs this delegate on transient errors, serialization failures and deadlocks.
        var result = await strategy.ExecuteAsync(
            async ct =>
            {
                committed = false;
                _postCommitActions.Clear();

                await using var transaction = await Database.BeginTransactionAsync(ToIsolationLevel(options.Isolation), ct).ConfigureAwait(false);
                _currentTransaction = transaction;
                _currentIsolation = options.Isolation;

                // Contexts that join ambient transactions (the notification engine) save inside this one.
                var ambient = TryGetAppService<AmbientTransaction>();
                var ownsAmbient = ambient?.TryOpen(this, transaction.GetDbTransaction()) ?? false;

                try
                {
                    var value = await operation(ct).ConfigureAwait(false);
                    if (value is Result { IsFailure: true } && options.RollbackOnFailure)
                    {
                        await transaction.RollbackAsync(ct).ConfigureAwait(false);
                        ChangeTracker.Clear();
                        if (ownsAmbient)
                        {
                            ambient!.RolledBack();
                        }

                        return value;
                    }

                    await transaction.CommitAsync(ct).ConfigureAwait(false);
                    committed = true;
                    return value;
                }
                catch
                {
                    await TryRollbackAsync(transaction).ConfigureAwait(false);
                    ChangeTracker.Clear();
                    if (ownsAmbient)
                    {
                        ambient!.RolledBack();
                    }

                    throw;
                }
                finally
                {
                    _currentTransaction = null;
                    if (ownsAmbient)
                    {
                        ambient!.Close(this);
                    }
                }
            },
            cancellationToken).ConfigureAwait(false);

        return (result, committed);
    }

    /// <summary>
    /// Rolls back after a failure without hiding it: when the failure was the commit itself (e.g. a serialization failure),
    /// the transaction is already completed and a second rollback would throw instead of the real error.
    /// </summary>
    private static async Task TryRollbackAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // Already completed by the failed commit: nothing to roll back.
        }
        catch (NpgsqlException)
        {
            // The connection broke: the server rolls the transaction back on its own.
        }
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

    private Error? FindUniqueError(string constraintName) =>
        string.IsNullOrEmpty(constraintName) ? null : TryGetAppService<IUniqueConstraintErrors>()?.Find(constraintName);

    private TService? TryGetAppService<TService>()
        where TService : class
    {
        try
        {
            return this.GetService<TService>();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static Failure Classify(Exception exception) => exception switch
    {
        ConcurrencyConflictException => Failure.Conflict,
        UniqueConstraintException => Failure.Unique,
        LockTimeoutException => Failure.LockTimeout,
        RetryLimitExceededException retry when IsRaceLoss(retry.InnerException) => Failure.Conflict,
        PostgresException or DbUpdateException when IsRaceLoss(exception) => Failure.Conflict,
        _ => Failure.None,
    };

    private static bool IsRaceLoss(Exception? exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected,
        DbUpdateException update => IsRaceLoss(update.InnerException),
        _ => false,
    };

    private async Task RunPostCommitActionsAsync(CancellationToken cancellationToken)
    {
        var actions = _postCommitActions.ToArray();
        _postCommitActions.Clear();

        foreach (var action in actions)
        {
            await action(cancellationToken).ConfigureAwait(false);
        }
    }

    private static IsolationLevel ToIsolationLevel(TransactionIsolation isolation) => isolation switch
    {
        TransactionIsolation.RepeatableRead => IsolationLevel.RepeatableRead,
        TransactionIsolation.Serializable => IsolationLevel.Serializable,
        _ => IsolationLevel.ReadCommitted,
    };

    private enum Failure
    {
        None,
        Conflict,
        Unique,
        LockTimeout,
    }

    /// <summary>Builds a failed <c>Result</c> / <c>Result&lt;T&gt;</c> for a generic TResult.</summary>
    private static class ResultFailure
    {
        private static readonly MethodInfo GenericFailure = typeof(Result).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == nameof(Result.Failure) && method.IsGenericMethodDefinition);

        public static bool TryCreate<TResult>(Error error, out TResult result)
        {
            var type = typeof(TResult);
            if (type == typeof(Result))
            {
                result = (TResult)(object)Result.Failure(error);
                return true;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Result<>))
            {
                result = (TResult)GenericFailure.MakeGenericMethod(type.GetGenericArguments()[0]).Invoke(null, [error])!;
                return true;
            }

            result = default!;
            return false;
        }
    }
}
