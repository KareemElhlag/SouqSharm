using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>
/// Read-only account lists for the team (projections, no aggregates). Staff accounts are never listed here:
/// they belong to /api/admin/staff (staff.manage).
/// </summary>
public interface IUserQueries
{
    /// <summary>
    /// Live individual and merchant accounts, newest first. <paramref name="search"/> (already trimmed, at most
    /// 100 characters) matches the email, the phone or the name; <paramref name="excludeUserIds"/> are left out.
    /// </summary>
    Task<PagedList<UserRow>> ListAsync(
        AccountType? type,
        UserStatus? status,
        string? search,
        IReadOnlyCollection<Guid> excludeUserIds,
        PageRequest page,
        CancellationToken cancellationToken = default);
}

public sealed record UserRow(
    Guid Id,
    AccountType AccountType,
    UserStatus Status,
    string DisplayName,
    string? Email,
    string? Phone,
    bool EmailConfirmed,
    bool PhoneConfirmed,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastLoginAtUtc);
