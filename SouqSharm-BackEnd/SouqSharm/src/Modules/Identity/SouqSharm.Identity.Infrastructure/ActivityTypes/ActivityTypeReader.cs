using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.ActivityTypes;

internal sealed class ActivityTypeReader(AccountsDbContext context) : IActivityTypeReader
{
    public Task<ActivityTypeInfo?> GetActiveAsync(ActivityCode code, CancellationToken cancellationToken = default) =>
        context.ActivityTypes.AsNoTracking()
            .Where(t => t.Code == code && t.IsActive)
            .Select(t => new ActivityTypeInfo(t.Code, t.Name, t.RequiresApproval))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ActivityTypeInfo>> ListActiveAsync(CancellationToken cancellationToken = default) =>
        await context.ActivityTypes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .Select(t => new ActivityTypeInfo(t.Code, t.Name, t.RequiresApproval))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
