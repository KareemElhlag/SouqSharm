using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Infrastructure.Persistence.Converters;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public abstract partial class ModuleDbContext
{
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

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);

        // The shared audit trail: mapped everywhere (same-transaction auditing), created only by AuditDbContext.
        modelBuilder.ApplyConfiguration(new AuditEntryConfiguration(ownsTable: this is AuditDbContext));

        // The domain-event outbox: mapped everywhere (the producing context stores the event row in its own
        // transaction), created only by PlatformSettingsDbContext. See DomainEventOutboxModelBuilderExtensions.
        modelBuilder.ApplyDomainEventOutbox(ownsTables: this is PlatformSettingsDbContext);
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

        // Domain events are stored as outbox rows, never as entity columns.
        configurationBuilder.IgnoreAny<IDomainEvent>();
    }
}
