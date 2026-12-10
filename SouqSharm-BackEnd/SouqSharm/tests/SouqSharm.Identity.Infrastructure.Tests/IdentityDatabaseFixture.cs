using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Primitives;
using Testcontainers.PostgreSql;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>One PostgreSQL 18 container with the Identity schema, shared by the test class. Needs Docker.</summary>
public sealed class IdentityDatabaseFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public ServiceProvider? Services { get; private set; }

    public string? SkipReason { get; private set; }

    public async ValueTask InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _container.StartAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SkipReason = $"Docker/PostgreSQL is not available: {ex.GetType().Name}. Start Docker Desktop to run PostgreSQL tests.";
            return;
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUser, SystemUser>();
        services.AddIdentityInfrastructure(_container.GetConnectionString());
        services.AddModuleDbContext<PlatformSettingsDbContext>(_container.GetConnectionString(), PlatformSettingsDbContext.SchemaName);
        Services = services.BuildServiceProvider(validateScopes: true);

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountsDbContext>().Database.EnsureCreatedAsync();

        // Users are [Audited]: the audit table (schema "audit") must exist too.
        await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();

        // Raised domain events are stored in the platform outbox in the same transaction: its tables must exist too.
        await scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>().Database.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (Services is not null)
        {
            await Services.DisposeAsync();
        }

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private sealed class SystemUser : ICurrentUser
    {
        public Guid? UserId => null;

        public bool IsAuthenticated => false;

        public LanguageCode PreferredLanguage => LanguageCode.English;
    }
}
