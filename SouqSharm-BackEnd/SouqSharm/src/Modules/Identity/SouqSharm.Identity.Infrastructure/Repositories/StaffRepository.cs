using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class StaffRepository(AccountsDbContext context)
    : EfRepository<AccountsDbContext, StaffMember, UserId>(context), IStaffRepository
{
    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) => Set.AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().OrderBy(s => s.DisplayName).ToListAsync(cancellationToken).ConfigureAwait(false);
}
