using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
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
/// Suspends / reactivates an account: the reason and actor go on the account, the security stamp changes and every
/// active session is revoked, so the person is out at once (refresh is refused).
/// </summary>
public sealed class AccountSuspension(
    IUserRepository users,
    ISessionRepository sessions,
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

        foreach (var session in await sessions.ListActiveAsync(user.Id, now, cancellationToken).ConfigureAwait(false))
        {
            session.Revoke(SessionRevokeReason.AccountDisabled, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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

/// <summary>POST /api/admin/users/{id}/suspend. The actor is the signed-in staff member.</summary>
public sealed record SuspendUserCommand(Guid UserId, string Reason, Guid ActorId) : ICommand;

/// <summary>POST /api/admin/users/{id}/restore.</summary>
public sealed record ReactivateUserCommand(Guid UserId, Guid ActorId) : ICommand;

/// <summary>GET /api/admin/users/{id}: the account and, when suspended, why and by whom.</summary>
public sealed record GetUserAccountQuery(Guid UserId) : IQuery<UserAccountResponse>;

public sealed record UserAccountResponse(
    Guid Id,
    string AccountType,
    string Status,
    string DisplayName,
    string? Email,
    string? Phone,
    bool IsVerified,
    string? SuspensionReason,
    Guid? SuspendedBy,
    DateTimeOffset? SuspendedAtUtc);

internal sealed class SuspendUserHandler(IAccountSuspension suspension) : ICommandHandler<SuspendUserCommand>
{
    public Task<Result> HandleAsync(SuspendUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return suspension.SuspendAsync(command.UserId, command.Reason, command.ActorId, cancellationToken);
    }
}

internal sealed class ReactivateUserHandler(IAccountSuspension suspension) : ICommandHandler<ReactivateUserCommand>
{
    public Task<Result> HandleAsync(ReactivateUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return suspension.ReactivateAsync(command.UserId, command.ActorId, cancellationToken);
    }
}

internal sealed class GetUserAccountHandler(IUserRepository users) : IQueryHandler<GetUserAccountQuery, UserAccountResponse>
{
    public async Task<Result<UserAccountResponse>> HandleAsync(GetUserAccountQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var user = await users.GetByIdAsync(new UserId(query.UserId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<UserAccountResponse>(UserErrors.NotFound);
        }

        var info = AccountDirectory.ToInfo(user);
        return new UserAccountResponse(
            user.Id.Value,
            user.AccountType.ToString(),
            user.Status.ToString(),
            info.DisplayName,
            user.Email?.Value,
            user.PhoneNumber?.Value,
            user.IsVerified,
            user.SuspensionReason,
            user.SuspendedBy,
            user.SuspendedAtUtc);
    }
}
