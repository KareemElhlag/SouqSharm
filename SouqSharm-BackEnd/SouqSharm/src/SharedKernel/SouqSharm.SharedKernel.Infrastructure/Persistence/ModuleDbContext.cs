using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Persistence.Converters;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Base class for every module's DbContext: its own PostgreSQL schema, entity configurations
/// picked up from the module assembly, shared conventions, soft-delete filters applied last,
/// and the module's <see cref="IUnitOfWork"/> including retry-safe transactions.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options), IUnitOfWork
{
    private readonly List<Func<CancellationToken, Task>> _postCommitActions = [];
    private IDbContextTransaction? _currentTransaction;
    private TransactionIsolation _currentIsolation;

    /// <summary>True while <see cref="ExecuteInTransactionAsync{TResult}"/> is running.</summary>
    public bool HasActiveTransaction => _currentTransaction is not null;

    /// <summary>Database schema owned by the module, e.g. "marketplace". No other module writes to it.</summary>
    protected abstract string Schema { get; }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionIsolation isolation = TransactionIsolation.ReadCommitted,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        // Nested call: join the outer transaction. Isolation cannot be raised once a transaction is open.
        if (_currentTransaction is not null)
        {
            if (isolation > _currentIsolation)
            {
                throw new InvalidOperationException(
                    $"Cannot raise isolation from {_currentIsolation} to {isolation} inside an open transaction; start the outer transaction with {isolation}.");
            }

            return await operation(cancellationToken).ConfigureAwait(false);
        }

        var committed = false;
        var strategy = Database.CreateExecutionStrategy();

        var result = await strategy.ExecuteAsync(
            async ct =>
            {
                committed = false;
                _postCommitActions.Clear();

                await using var transaction = await Database.BeginTransactionAsync(ToIsolationLevel(isolation), ct).ConfigureAwait(false);
                _currentTransaction = transaction;
                _currentIsolation = isolation;

                try
                {
                    var value = await operation(ct).ConfigureAwait(false);
                    if (value is Result { IsFailure: true })
                    {
                        await transaction.RollbackAsync(ct).ConfigureAwait(false);
                        ChangeTracker.Clear();
                        return value;
                    }

                    await transaction.CommitAsync(ct).ConfigureAwait(false);
                    committed = true;
                    return value;
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    ChangeTracker.Clear();
                    throw;
                }
                finally
                {
                    _currentTransaction = null;
                }
            },
            cancellationToken).ConfigureAwait(false);

        if (committed)
        {
            await RunPostCommitActionsAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _postCommitActions.Clear();
        }

        return result;
    }

    /// <summary>
    /// All save overloads end here: concurrency losses become <see cref="ConcurrencyConflictException"/>,
    /// unique violations <see cref="UniqueConstraintException"/> (provider-free exceptions for the application).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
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

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);

        // The shared audit trail: mapped everywhere (same-transaction auditing), created only by AuditDbContext.
        modelBuilder.ApplyConfiguration(new AuditEntryConfiguration(ownsTable: this is AuditDbContext));
        ConfigureModel(modelBuilder);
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
        configurationBuilder.Properties<LocalizedText>().HaveConversion<LocalizedTextConverter>().HaveColumnType("jsonb");

        // Domain events live in memory only.
        configurationBuilder.IgnoreAny<IDomainEvent>();
    }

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
}
