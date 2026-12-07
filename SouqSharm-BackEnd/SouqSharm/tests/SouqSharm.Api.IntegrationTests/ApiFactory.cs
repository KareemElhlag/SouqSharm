using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// Runs the real host (Development, so the Diagnostics module is on) in memory, on a throw-away PostgreSQL 18 container.
/// Without Docker the host still runs; tests that need the database skip themselves via <see cref="DatabaseSkipReason"/>.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private PostgreSqlContainer? _database;

    public string? DatabaseSkipReason { get; private set; }

    public async ValueTask InitializeAsync()
    {
        try
        {
            _database = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _database.StartAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _database = null;
            DatabaseSkipReason = $"Docker/PostgreSQL is not available: {ex.GetType().Name}. Start Docker Desktop to run database tests.";
        }

        if (_database is not null)
        {
            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AccountsDbContext>().Database.EnsureCreatedAsync();

            // EnsureCreated does nothing once the database has tables: the second schema needs CreateTables.
            await scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>().Database
                .GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
            await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database
                .GetService<IRelationalDatabaseCreator>().CreateTablesAsync();

            // The other module schemas (stores, listings, reviews, commerce, bookables, storage, platform settings).
            foreach (var context in new DbContext[]
            {
                scope.ServiceProvider.GetRequiredService<SouqSharm.SharedServices.Storage.Infrastructure.Persistence.StorageDbContext>(),
                scope.ServiceProvider.GetRequiredService<SouqSharm.Stores.Infrastructure.Persistence.StoresDbContext>(),
                scope.ServiceProvider.GetRequiredService<SouqSharm.Listings.Infrastructure.Persistence.ListingsDbContext>(),
                scope.ServiceProvider.GetRequiredService<SouqSharm.Reviews.Infrastructure.Persistence.ReviewsDbContext>(),
                scope.ServiceProvider.GetRequiredService<SouqSharm.Commerce.Infrastructure.Persistence.CommerceDbContext>(),
                scope.ServiceProvider.GetRequiredService<SouqSharm.Bookables.Infrastructure.Persistence.BookablesDbContext>(),
                scope.ServiceProvider.GetRequiredService<SouqSharm.SharedKernel.Infrastructure.Settings.PlatformSettingsDbContext>(),
            })
            {
                await context.Database.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
            }
        }
    }

    /// <summary>Settings a derived factory changes for its test class.</summary>
    protected virtual IEnumerable<(string Key, string Value)> ExtraSettings() => [];

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Development");

        // Per-factory settings (each test class has its own database). They reach WebApplication.CreateBuilder
        // as host settings, so modules see them when they register.
        if (_database is not null)
        {
            builder.UseSetting("ConnectionStrings:SouqSharm", _database.GetConnectionString());
        }

        // Tests register many accounts from one client: lift the per-client limits (the strict policy stays as configured).
        builder.UseSetting("Platform:RateLimiting:PermitLimit", "100000");
        builder.UseSetting("Platform:RateLimiting:RegistrationPermitLimit", "100000");

        // Tests never ship logs or traces anywhere (no Seq needed to run them).
        builder.UseSetting("Observability:Seq:Url", string.Empty);
        builder.UseSetting("Observability:Otlp:TracesEndpoint", string.Empty);
        builder.UseSetting("Observability:Otlp:MetricsEndpoint", string.Empty);

        foreach (var (key, value) in ExtraSettings())
        {
            builder.UseSetting(key, value);
        }
    }
}
