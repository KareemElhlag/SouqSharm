using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Accounts;

/// <summary><see cref="IAccountDirectory"/> for other modules.</summary>
public sealed class AccountDirectory(IUserRepository users) : IAccountDirectory
{
    public async Task<AccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false);
        return user is null ? null : ToInfo(user);
    }

    internal static AccountInfo ToInfo(User user) => new(
        user.Id.Value,
        (AccountKind)(int)user.AccountType,
        (AccountState)(int)user.Status,
        user.IsVerified,
        user switch
        {
            Individual individual => $"{individual.FirstName} {individual.LastName}",
            Merchant merchant => merchant.DisplayName,
            StaffMember staff => staff.DisplayName,
            _ => user.Email?.Value ?? user.PhoneNumber?.Value ?? string.Empty,
        },
        user.PreferredLanguage.ToIsoCode(),
        user.Email is not null,
        user.EmailConfirmed);
}

/// <summary>
/// <see cref="IHoldBlocker"/> for customers: a suspended buyer keeps a store's requests from them on hold when the store
/// is restored. Reads through the scoped Identity context (an account reactivated in the same request counts as active).
/// </summary>
public sealed class CustomerHoldBlocker(IUserRepository users) : IHoldBlocker
{
    public HoldSubject Subject => HoldSubject.Customer;

    public async Task<IReadOnlySet<Guid>> BlockedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var blocked = new HashSet<Guid>();
        foreach (var id in ids.Distinct())
        {
            var user = await users.GetByIdAsync(new UserId(id), cancellationToken).ConfigureAwait(false);
            if (user is { Status: UserStatus.Suspended })
            {
                blocked.Add(id);
            }
        }

        return blocked;
    }
}

/// <summary>
/// Suspends / reactivates an account: the reason and actor go on the account, the security stamp changes and every
/// active session is revoked, so the person is out at once (refresh is refused).
/// </summary>
public sealed class AccountSuspension(
    IUserRepository users,
    ISessionRepository sessions,
    ISessionValidator sessionValidator,
    IIdentityUnitOfWork unitOfWork,
    IClock clock) : IAccountSuspension
{
    public async Task<Result> SuspendAsync(Guid userId, string reason, Guid actorId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var user = await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var suspended = user.Suspend(reason, actorId, now);
        if (suspended.IsFailure)
        {
            return suspended;
        }

        var revoked = await sessions.ListActiveAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        foreach (var session in revoked)
        {
            session.Revoke(SessionRevokeReason.AccountDisabled, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // This server stops accepting the old access tokens at once (other servers within the validator cache time).
        foreach (var session in revoked)
        {
            sessionValidator.Forget(session.Id);
        }

        return Result.Success();
    }

    public async Task<Result> ReactivateAsync(Guid userId, Guid actorId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var reactivated = user.Reactivate(actorId, clock.UtcNow);
        if (reactivated.IsFailure)
        {
            return reactivated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
