using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

/// <summary>
/// Used only by "dotnet ef" (migrations). Connection: env SOUQSHARM_CONNECTION, else the local docker-compose database.
/// Same model options as runtime (schema history table, snake_case); interceptors are not needed at design time.
/// </summary>
public sealed class NotificationCenterDbContextFactory : IDesignTimeDbContextFactory<NotificationCenterDbContext>
{
    private const string LocalDevelopment = "Host=localhost;Port=5433;Database=souqsharm;Username=souqsharm;Password=souqsharm_dev";

    public NotificationCenterDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("SOUQSHARM_CONNECTION") ?? LocalDevelopment;
        var options = new DbContextOptionsBuilder<NotificationCenterDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, NotificationCenterDbContext.SchemaName))
            .UseSouqNaming()
            .Options;

        return new NotificationCenterDbContext(options);
    }
}
