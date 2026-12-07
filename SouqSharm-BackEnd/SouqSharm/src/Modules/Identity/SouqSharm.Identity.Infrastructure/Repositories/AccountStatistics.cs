using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

/// <summary>
/// Dashboard counts. users.created_at has no index yet: a scan of the users table, fine at today's size (see the report).
/// Deleted accounts do not count (soft-delete filter).
/// </summary>
internal sealed class AccountStatistics(AccountsDbContext context) : IAccountStatistics
{
    public async Task<RegistrationCounts> RegistrationsSinceAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken = default)
    {
        var counts = await context.Users.AsNoTracking()
            .Where(u => u.CreatedAtUtc >= sinceUtc && (u.AccountType == AccountType.Individual || u.AccountType == AccountType.Merchant))
            .GroupBy(u => u.AccountType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new RegistrationCounts(
            counts.FirstOrDefault(c => c.Type == AccountType.Individual)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Type == AccountType.Merchant)?.Count ?? 0);
    }
}
