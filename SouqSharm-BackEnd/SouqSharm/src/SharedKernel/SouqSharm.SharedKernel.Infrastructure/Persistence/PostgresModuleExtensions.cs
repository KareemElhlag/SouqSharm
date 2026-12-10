using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Auditing;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public static class PostgresModuleExtensions
{
    /// <summary>Connection string name shared by all modules (one database, one schema per module).</summary>
    public const string DefaultConnectionStringName = "SouqSharm";

    /// <summary>Reads <c>ConnectionStrings:SouqSharm</c>; missing configuration is a startup error.</summary>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string schema,
        string connectionStringName = DefaultConnectionStringName)
        where TContext : ModuleDbContext
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(connectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Connection string '{connectionStringName}' is not configured.");
        }

        // Persistence:MaxRetries (optional). Read without the binder package: one integer.
        if (int.TryParse(configuration[$"{PersistenceSettings.SectionName}:{nameof(PersistenceSettings.MaxRetries)}"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxRetries) && maxRetries >= 0)
        {
            services.Replace(ServiceDescriptor.Singleton(new PersistenceSettings { MaxRetries = maxRetries }));
        }

        return services.AddModuleDbContext<TContext>(connectionString, schema);
    }

    /// <summary>
    /// Registers a module DbContext on PostgreSQL with: the module schema (also for the migrations history table), snake_case names,
    /// retry on transient failures, the shared interceptors, and a "ready" health check.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        string connectionString,
        string schema)
        where TContext : ModuleDbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);

        services.AddSharedKernelInfrastructure();
        services.TryAddScoped<AmbientTransaction>();

        // A context that joins ambient transactions gets a connection it does not own (see AmbientTransaction).
        var joinsAmbient = typeof(IJoinsAmbientTransaction).IsAssignableFrom(typeof(TContext));
        if (joinsAmbient)
        {
            services.TryAddScoped(_ => new OwnConnection<TContext>(connectionString));
        }

        services.AddDbContext<TContext>((sp, options) =>
        {
            void ConfigureNpgsql(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder npgsql) => npgsql
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema)
                .EnableRetryOnFailure(
                    maxRetryCount: (sp.GetService<PersistenceSettings>() ?? PersistenceSettings.Default).MaxRetries,
                    maxRetryDelay: TimeSpan.FromSeconds(1),
                    errorCodesToAdd: null);

            var configured = joinsAmbient
                ? options.UseNpgsql(sp.GetRequiredService<OwnConnection<TContext>>().Connection, ConfigureNpgsql)
                : options.UseNpgsql(connectionString, ConfigureNpgsql);
            configured.UseSouqNaming().AddSharedKernelInterceptors(sp);
        });

        services.AddHealthChecks().AddDbContextCheck<TContext>(name: $"db-{schema}", tags: ["ready"]);

        // Every host with a module database also gets the audit trail (schema "audit") on the same database.
        if (typeof(TContext) != typeof(AuditDbContext) && !services.Any(d => d.ServiceType == typeof(AuditDbContext)))
        {
            services.AddModuleDbContext<AuditDbContext>(connectionString, AuditDbContext.SchemaName);
            services.TryAddScoped<IAuditLog, AuditLog>();
            services.TryAddScoped<AuditReader>();
        }

        return services;
    }
}
