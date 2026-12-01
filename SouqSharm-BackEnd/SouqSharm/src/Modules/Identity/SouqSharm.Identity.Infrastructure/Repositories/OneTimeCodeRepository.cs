using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.Identity.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class OneTimeCodeRepository(AccountsDbContext context) : IOneTimeCodeRepository
{
    public Task<OneTimeCode?> GetLatestUsableAsync(UserId userId, OtpPurpose purpose, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Usable(userId, purpose, now).OrderByDescending(c => c.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<OneTimeCode>> ListUsableAsync(UserId userId, OtpPurpose purpose, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        await Usable(userId, purpose, now).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<DateTimeOffset?> LastIssuedAtAsync(string destination, OtpPurpose purpose, CancellationToken cancellationToken = default) =>
        await context.OneTimeCodes.AsNoTracking()
            .Where(c => c.Destination == destination && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => (DateTimeOffset?)c.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<int> CountIssuedSinceAsync(string destination, OtpPurpose purpose, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        context.OneTimeCodes.AsNoTracking()
            .CountAsync(c => c.Destination == destination && c.Purpose == purpose && c.CreatedAtUtc >= since, cancellationToken);

    public async Task<int> CountFailedAttemptsSinceAsync(UserId userId, OtpPurpose purpose, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        await context.OneTimeCodes.AsNoTracking()
            .Where(c => c.UserId == userId && c.Purpose == purpose && c.CreatedAtUtc >= since)
            .SumAsync(c => c.FailedAttempts, cancellationToken)
            .ConfigureAwait(false);

    public void Add(OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        context.OneTimeCodes.Add(code);
    }

    private IQueryable<OneTimeCode> Usable(UserId userId, OtpPurpose purpose, DateTimeOffset now) =>
        context.OneTimeCodes.Where(c =>
            c.UserId == userId && c.Purpose == purpose && c.ConsumedAtUtc == null && c.InvalidatedAtUtc == null && c.ExpiresAtUtc > now);
}
