using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Infrastructure.Sessions;

/// <summary>
/// One indexed lookup per session per <see cref="CacheFor"/> (not per request). A revoke on this server is visible
/// at once (<see cref="Forget"/>); on other servers within <see cref="CacheFor"/>.
/// </summary>
internal sealed class CachedSessionValidator(IdentityDbContext context, IMemoryCache cache, IClock clock) : ISessionValidator
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public async Task<bool> IsActiveAsync(SessionId sessionId, UserId userId, CancellationToken cancellationToken = default)
    {
        var key = Key(sessionId);
        if (cache.TryGetValue(key, out bool active))
        {
            return active;
        }

        var now = clock.UtcNow;
        active = await context.Sessions.AsNoTracking()
            .AnyAsync(s => s.Id == sessionId && s.UserId == userId && s.RevokedAtUtc == null && s.ExpiresAtUtc > now, cancellationToken)
            .ConfigureAwait(false);

        cache.Set(key, active, CacheFor);
        return active;
    }

    public void Forget(SessionId sessionId) => cache.Remove(Key(sessionId));

    private static string Key(SessionId sessionId) => "identity:session:" + sessionId.Value.ToString("N");
}
