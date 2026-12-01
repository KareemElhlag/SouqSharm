using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class SessionRepository(AccountsDbContext context)
    : EfRepository<AccountsDbContext, UserSession, SessionId>(context), ISessionRepository
{
    public async Task<IReadOnlyList<UserSession>> ListActiveAsync(UserId userId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        await Set
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null && s.ExpiresAtUtc > now)
            .OrderBy(s => s.AuthenticatedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

internal sealed class RefreshTokenRepository(AccountsDbContext context) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public void Add(RefreshToken token)
    {
        ArgumentNullException.ThrowIfNull(token);
        context.RefreshTokens.Add(token);
    }
}
