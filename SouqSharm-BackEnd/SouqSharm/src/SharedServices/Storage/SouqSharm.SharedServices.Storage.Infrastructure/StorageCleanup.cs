using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Application.Domain;
using SouqSharm.SharedServices.Storage.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.Storage.Infrastructure;

/// <summary>
/// Every hour: deletes released objects and uploads nobody claimed within Storage:UnclaimedHours — the bytes first,
/// then the row (a failed byte delete keeps the row, so the next run tries again).
/// </summary>
internal sealed partial class StorageCleanup(IServiceScopeFactory scopes, StorageSettings settings, ILogger<StorageCleanup> logger) : BackgroundService
{
    private const int BatchSize = 500;
    private static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(FirstRunDelay, stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var removed = await RunOnceAsync(stoppingToken).ConfigureAwait(false);
                if (removed > 0)
                {
                    LogCleaned(logger, removed);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }

            await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
        }
    }

    internal async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StorageDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IProviderRegistry<IObjectStorage>>().Default;
        var unclaimedBefore = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow.AddHours(-settings.UnclaimedHours);

        var doomed = await db.StoredObjects
            .Where(o => o.State == StoredObjectState.Released || (o.State == StoredObjectState.Uploaded && o.CreatedAtUtc < unclaimedBefore))
            .OrderBy(o => o.CreatedAtUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var removed = 0;
        foreach (var stored in doomed)
        {
            var deleted = await storage.DeleteAsync(stored.Key, cancellationToken).ConfigureAwait(false);
            if (deleted.IsSuccess)
            {
                db.StoredObjects.Remove(stored);
                removed++;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return removed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Storage clean-up deleted {Count} object(s).")]
    private static partial void LogCleaned(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Storage clean-up failed; it runs again in an hour.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
