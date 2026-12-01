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
        services.AddDbContext<TContext>((sp, options) => options
            .UseNpgsql(connectionString, npgsql => npgsql
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema)
                .EnableRetryOnFailure())
            .UseSnakeCaseNamingConvention()
            .AddSharedKernelInterceptors(sp));

        services.AddHealthChecks().AddDbContextCheck<TContext>(name: $"db-{schema}", tags: ["ready"]);

        // Every host with a module database also gets the audit trail (schema "audit") on the same database.
        if (typeof(TContext) != typeof(AuditDbContext) && !services.Any(d => d.ServiceType == typeof(AuditDbContext)))
        {
            services.AddModuleDbContext<AuditDbContext>(connectionString, AuditDbContext.SchemaName);
            services.TryAddScoped<IAuditLog, AuditLog>();
        }

        return services;
    }
}
