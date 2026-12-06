using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Commerce.Infrastructure.Persistence;

/// <summary>Used only by "dotnet ef". Connection: env SOUQSHARM_CONNECTION, else the local docker-compose database.</summary>
public sealed class CommerceDbContextFactory : IDesignTimeDbContextFactory<CommerceDbContext>
{
    private const string LocalDevelopment = "Host=localhost;Port=5433;Database=souqsharm;Username=souqsharm;Password=souqsharm_dev";

    public CommerceDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("SOUQSHARM_CONNECTION") ?? LocalDevelopment;
        var options = new DbContextOptionsBuilder<CommerceDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, CommerceDbContext.SchemaName))
            .UseSouqNaming()
            .Options;

        return new CommerceDbContext(options);
    }
}
