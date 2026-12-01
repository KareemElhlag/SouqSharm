using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Infrastructure.Maintenance;

/// <summary>
/// Once a day (review H4): deletes one-time codes, sessions and refresh tokens that expired or were revoked longer than
/// <see cref="IdentityCleanupSettings.RetentionDays"/> ago, and releases abandoned registrations (never verified, never
/// signed in, older than <see cref="RegistrationSettings.UnverifiedAccountTtlDays"/>). Logs counts only.
/// </summary>
internal sealed partial class IdentityCleanup(
    IServiceScopeFactory scopes,
    IdentityCleanupSettings settings,
    RegistrationSettings registration,
    ILogger<IdentityCleanup> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Enabled)
        {
            return;
        }

        await Task.Delay(FirstRunDelay, stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                DateTimeOffset now;
                await using (var scope = scopes.CreateAsyncScope())
                {
                    now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
                }

                var result = await RunOnceAsync(now, stoppingToken).ConfigureAwait(false);
                LogCleaned(logger, result.Codes, result.Sessions, result.RefreshTokens, result.AbandonedAccounts);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(logger, exception);
            }

            await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
        }
    }

    internal async Task<IdentityCleanupResult> RunOnceAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        var cutoff = now.AddDays(-settings.RetentionDays);

        // Expired tokens can never be redeemed, so reuse detection loses nothing when they go.
        var refreshTokens = await db.RefreshTokens
            .Where(t => t.ExpiresAtUtc < cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // Their remaining refresh tokens go with them (FK on delete cascade).
        var sessions = await db.Sessions
            .Where(s => s.ExpiresAtUtc < cutoff || s.RevokedAtUtc < cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // Rate limits only look at the last hour; nothing they need is this old.
        var codes = await db.OneTimeCodes
            .Where(c => c.ExpiresAtUtc < cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var abandoned = await ReleaseAbandonedAsync(db, now, cancellationToken).ConfigureAwait(false);
        return new IdentityCleanupResult(codes, sessions, refreshTokens, abandoned);
    }

    /// <summary>Same rule as <c>User.IsAbandonedRegistration</c>; removed through the context so soft delete and audit apply.</summary>
    private async Task<int> ReleaseAbandonedAsync(AccountsDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var createdBefore = now - TimeSpan.FromDays(registration.UnverifiedAccountTtlDays);
        var users = await db.Users
            .Where(u => !u.EmailConfirmed && !u.PhoneConfirmed && u.LastLoginAtUtc == null && u.CreatedAtUtc < createdBefore)
            .OrderBy(u => u.CreatedAtUtc)
            .Take(settings.AbandonedBatchSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (users.Count == 0)
        {
            return 0;
        }

        db.Users.RemoveRange(users);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return users.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Identity clean-up removed {Codes} code(s), {Sessions} session(s), {RefreshTokens} refresh token(s) and released {Abandoned} abandoned registration(s).")]
    private static partial void LogCleaned(ILogger logger, int codes, int sessions, int refreshTokens, int abandoned);

    [LoggerMessage(Level = LogLevel.Error, Message = "Identity clean-up failed; it runs again tomorrow.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

/// <summary>What one clean-up run removed.</summary>
internal readonly record struct IdentityCleanupResult(int Codes, int Sessions, int RefreshTokens, int AbandonedAccounts);
