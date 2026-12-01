using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Staff;

/// <summary>
/// One lookup per staff member per <see cref="CacheFor"/>. A change on this server is visible at once
/// (<see cref="Forget"/>); on other servers within <see cref="CacheFor"/>. Suspended or deleted staff have none.
/// </summary>
internal sealed class CachedStaffPermissionReader(AccountsDbContext context, IMemoryCache cache) : IStaffPermissionReader
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    private static readonly IReadOnlySet<string> None = new HashSet<string>(StringComparer.Ordinal);

    public async Task<IReadOnlySet<string>> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var key = Key(userId);
        if (cache.TryGetValue(key, out IReadOnlySet<string>? cached) && cached is not null)
        {
            return cached;
        }

        var id = new UserId(userId);
        var member = await context.StaffMembers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && s.Status == UserStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        var permissions = member is null ? None : new HashSet<string>(member.Permissions, StringComparer.Ordinal);
        cache.Set(key, permissions, CacheFor);
        return permissions;
    }

    public void Forget(Guid userId) => cache.Remove(Key(userId));

    private static string Key(Guid userId) => "identity:staff-permissions:" + userId.ToString("N");
}
