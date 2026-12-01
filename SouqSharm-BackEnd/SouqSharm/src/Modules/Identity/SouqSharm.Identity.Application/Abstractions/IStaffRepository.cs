using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Abstractions;

public interface IStaffRepository : IRepository<StaffMember, UserId>
{
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Live permission lookup for authorization (cached briefly). <see cref="Forget"/> after a change so the next request
/// on this instance sees it at once.
/// </summary>
public interface IStaffPermissionReader
{
    Task<IReadOnlySet<string>> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    void Forget(Guid userId);
}
