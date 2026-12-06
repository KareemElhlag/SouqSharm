using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.Storage.Infrastructure.Persistence;

/// <summary>Used only by "dotnet ef" (migrations). Connection: env SOUQSHARM_CONNECTION, else the local docker-compose database.</summary>
public sealed class StorageDbContextFactory : IDesignTimeDbContextFactory<StorageDbContext>
{
    private const string LocalDevelopment = "Host=localhost;Port=5433;Database=souqsharm;Username=souqsharm;Password=souqsharm_dev";

    public StorageDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("SOUQSHARM_CONNECTION") ?? LocalDevelopment;
        var options = new DbContextOptionsBuilder<StorageDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, StorageDbContext.SchemaName))
            .UseSouqNaming()
            .Options;

        return new StorageDbContext(options);
    }
}
