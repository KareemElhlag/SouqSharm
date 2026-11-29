using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Base class for every module's DbContext: its own PostgreSQL schema, entity configurations
/// picked up from the module assembly, shared conventions, and soft-delete filters applied last.
/// It is the module's <see cref="IUnitOfWork"/>.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options), IUnitOfWork
{
    /// <summary>Database schema owned by the module, e.g. "marketplace". No other module writes to it.</summary>
    protected abstract string Schema { get; }

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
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
    }
}
