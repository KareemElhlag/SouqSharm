using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Accounts;

// User management for the team (/api/admin/users, permission users.manage). Individuals and merchants only:
// staff accounts stay with /api/admin/staff (staff.manage) and answer 404 here.

/// <summary>GET /api/admin/users?type&amp;status&amp;search&amp;page&amp;pageSize.</summary>
/// <param name="Type">individual or merchant (any when empty).</param>
/// <param name="Status">Active, Suspended or Closed (any when empty).</param>
public sealed record ListUsersQuery(string? Type, string? Status, string? Search, int Page = 1, int PageSize = PageRequest.DefaultPageSize)
    : IQuery<PagedList<UserListItem>>;

public sealed record UserListItem(
    Guid Id,
    string AccountType,
    string Status,
    string DisplayName,
    string? Email,
    string? Phone,
    bool EmailConfirmed,
    bool PhoneConfirmed,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastLoginAtUtc);

/// <summary>GET /api/admin/users/{id}: the account, why and by whom it was suspended, and a merchant's store.</summary>
public sealed record GetUserAccountQuery(Guid UserId) : IQuery<UserAccountResponse>;

public sealed record UserAccountResponse(
    Guid Id,
    string AccountType,
    string Status,
    string DisplayName,
    string? Email,
    string? Phone,
    bool EmailConfirmed,
    bool PhoneConfirmed,
    bool IsVerified,
    string PreferredLanguage,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastLoginAtUtc,
    string? SuspensionReason,
    Guid? SuspendedBy,
    DateTimeOffset? SuspendedAtUtc,
    OwnedStore? Store,
    IReadOnlyList<CustomerAddressView>? Addresses = null);

/// <summary>
/// A customer's saved address as the team sees it (staff only: never in merchant, order, booking or WhatsApp output,
/// never required to order or book). Null list for merchants.
/// </summary>
public sealed record CustomerAddressView(Guid Id, string Label, string City, string Area, string Street, string? Building, double? Latitude, double? Longitude, bool IsDefault);

/// <summary>POST /api/admin/users/{id}/suspend. The actor is the signed-in staff member.</summary>
public sealed record SuspendUserCommand(Guid UserId, string Reason, Guid ActorId) : ICommand;

/// <summary>POST /api/admin/users/{id}/restore.</summary>
public sealed record ReactivateUserCommand(Guid UserId, Guid ActorId) : ICommand;

/// <summary>POST /api/admin/users/{id}/close: final, the account cannot be restored.</summary>
public sealed record CloseUserCommand(Guid UserId, string Reason, Guid ActorId) : ICommand;

internal static class UserAdmin
{
    public const int MaxSearchLength = 100;

    /// <summary>Individuals and merchants only; staff accounts are invisible to user management.</summary>
    public static async Task<User?> FindManagedAsync(IUserRepository users, Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false);
        return user is null || user.AccountType == AccountType.Staff ? null : user;
    }

    public static string? Search(string? search)
    {
        var text = search?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length > MaxSearchLength ? text[..MaxSearchLength] : text;
    }

    public static Result<string> Reason(string? reason)
    {
        var text = reason?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > User.MaxSuspensionReasonLength
            ? Result.Failure<string>(UserErrors.ReasonRequired(User.MaxSuspensionReasonLength).ForField("reason"))
            : text;
    }

    public static Dictionary<string, string?> Details(string? reason, OwnedStore? store) => new(StringComparer.Ordinal)
    {
        ["reason"] = reason,
        ["storeId"] = store?.StoreId.ToString(),
        ["storeNumber"] = store?.StoreNumber,
    };

    /// <summary>One transaction, no retry: the account change and the requests it holds or releases commit together.</summary>
    public static TransactionOptions Once { get; } = new() { RetryOnConflict = false, MaxRetries = 0 };
}

internal sealed class ListUsersHandler(IUserQueries queries) : IQueryHandler<ListUsersQuery, PagedList<UserListItem>>
{
    public async Task<Result<PagedList<UserListItem>>> HandleAsync(ListUsersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        AccountType? type = null;
        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            if (!Enum.TryParse<AccountType>(query.Type, ignoreCase: true, out var parsed)
                || parsed is not (AccountType.Individual or AccountType.Merchant))
            {
                return UserErrors.TypeInvalid.ForField("type");
            }

            type = parsed;
        }

        UserStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<UserStatus>(query.Status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return UserErrors.StatusInvalid.ForField("status");
            }

            status = parsed;
        }

        var rows = await queries.ListAsync(
            type, status, UserAdmin.Search(query.Search), [], new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);

        return rows.Map(r => new UserListItem(
            r.Id, r.AccountType.ToString(), r.Status.ToString(), r.DisplayName, r.Email, r.Phone,
            r.EmailConfirmed, r.PhoneConfirmed, r.CreatedAtUtc, r.LastLoginAtUtc));
    }
}

internal sealed class GetUserAccountHandler(IUserRepository users, IOwnedStoreActions stores)
    : IQueryHandler<GetUserAccountQuery, UserAccountResponse>
{
    public async Task<Result<UserAccountResponse>> HandleAsync(GetUserAccountQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var user = await UserAdmin.FindManagedAsync(users, query.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<UserAccountResponse>(UserErrors.NotFound);
        }

        var store = user.AccountType == AccountType.Merchant
            ? await stores.FindByOwnerAsync(query.UserId, cancellationToken).ConfigureAwait(false)
            : null;

        var info = AccountDirectory.ToInfo(user);
        return new UserAccountResponse(
            user.Id.Value,
            user.AccountType.ToString(),
            user.Status.ToString(),
            info.DisplayName,
            user.Email?.Value,
            user.PhoneNumber?.Value,
            user.EmailConfirmed,
            user.PhoneConfirmed,
            user.IsVerified,
            info.PreferredLanguage,
            user.CreatedAtUtc,
            user.LastLoginAtUtc,
            user.SuspensionReason,
            user.SuspendedBy,
            user.SuspendedAtUtc,
            store,
            user is Individual individual
                ? individual.Addresses
                    .OrderByDescending(a => a.IsDefault)
                    .Select(a => new CustomerAddressView(a.Id, a.Label, a.City, a.Area, a.Street, a.Building, a.Latitude, a.Longitude, a.IsDefault))
                    .ToList()
                : null);
    }
}

/// <summary>
/// Suspends an individual or a merchant: sign-in and refresh are refused and every session ends. A merchant whose
/// store is Active goes through the Stores store-and-owner suspension (the same rule as suspend-with-owner), so a
/// live store is never left without a responsible account; any other merchant is suspended alone.
/// </summary>
internal sealed class SuspendUserHandler(
    IUserRepository users,
    IAccountSuspension suspension,
    IOwnedStoreActions stores,
    IEnumerable<IOpenRequestHolds> holds,
    IIdentityUnitOfWork unitOfWork,
    IAuditLog audit) : ICommandHandler<SuspendUserCommand>
{
    public async Task<Result> HandleAsync(SuspendUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await UserAdmin.FindManagedAsync(users, command.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (user.Status != UserStatus.Active)
        {
            return UserErrors.InvalidTransition(user.Status, UserStatus.Suspended);
        }

        var reason = UserAdmin.Reason(command.Reason);
        if (reason.IsFailure)
        {
            return reason.Error;
        }

        var store = user.AccountType == AccountType.Merchant
            ? await stores.FindByOwnerAsync(command.UserId, cancellationToken).ConfigureAwait(false)
            : null;

        // The customer's own open requests go on hold in the same transaction as the suspension. A merchant whose store
        // is live goes through the store-and-owner suspension, which holds the store's requests in the store transaction.
        var held = new Dictionary<string, int>(StringComparer.Ordinal);
        var suspended = store is { IsActive: true }
            ? await stores.SuspendStoreAndOwnerAsync(store.StoreId, reason.Value, command.ActorId, cancellationToken).ConfigureAwait(false)
            : await unitOfWork.ExecuteInTransactionAsync<Result>(
                async ct =>
                {
                    var done = await suspension.SuspendAsync(command.UserId, reason.Value, command.ActorId, ct).ConfigureAwait(false);
                    if (done.IsFailure)
                    {
                        return done;
                    }

                    held.Clear();
                    foreach (var requests in holds)
                    {
                        held[requests.Kind] = await requests.HoldAsync(HoldTarget.Customer(command.UserId), reason.Value, command.ActorId, ct).ConfigureAwait(false);
                    }

                    return Result.Success();
                },
                UserAdmin.Once,
                cancellationToken).ConfigureAwait(false);
        if (suspended.IsFailure)
        {
            return suspended;
        }

        var details = UserAdmin.Details(reason.Value, store is { IsActive: true } ? store : null);
        foreach (var (kind, count) in held)
        {
            details["held." + kind] = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await audit.RecordAsync(
            AuditActions.UserSuspended, nameof(User), command.UserId.ToString(), details,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

/// <summary>
/// Reactivates a suspended account and, in the same transaction, puts the customer's requests on hold back to their
/// status. A store suspended with its owner (and its requests) is restored from the store screen.
/// </summary>
internal sealed class ReactivateUserHandler(
    IUserRepository users,
    IAccountSuspension suspension,
    IEnumerable<IOpenRequestHolds> holds,
    IIdentityUnitOfWork unitOfWork,
    IAuditLog audit)
    : ICommandHandler<ReactivateUserCommand>
{
    public async Task<Result> HandleAsync(ReactivateUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await UserAdmin.FindManagedAsync(users, command.UserId, cancellationToken).ConfigureAwait(false) is null)
        {
            return UserErrors.NotFound;
        }

        var released = new Dictionary<string, string?>(StringComparer.Ordinal);
        var restored = await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var done = await suspension.ReactivateAsync(command.UserId, command.ActorId, ct).ConfigureAwait(false);
                if (done.IsFailure)
                {
                    return done;
                }

                released.Clear();
                foreach (var requests in holds)
                {
                    var count = await requests.ReleaseAsync(HoldTarget.Customer(command.UserId), command.ActorId, ct).ConfigureAwait(false);
                    released["released." + requests.Kind] = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                return Result.Success();
            },
            UserAdmin.Once,
            cancellationToken).ConfigureAwait(false);
        if (restored.IsFailure)
        {
            return restored;
        }

        await audit.RecordAsync(
            AuditActions.UserRestored, nameof(User), command.UserId.ToString(), released, cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

/// <summary>
/// Closes an account for good (from Active or Suspended) and ends every session. A merchant who still owns a store
/// that is not Closed is refused (409): the store must be closed or the owner unlinked first.
/// </summary>
internal sealed class CloseUserHandler(
    IUserRepository users,
    ISessionRepository sessions,
    ISessionValidator sessionValidator,
    IOwnedStoreActions stores,
    IEnumerable<IOpenRequestHolds> holds,
    IIdentityUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock) : ICommandHandler<CloseUserCommand>
{
    public async Task<Result> HandleAsync(CloseUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await UserAdmin.FindManagedAsync(users, command.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var reason = UserAdmin.Reason(command.Reason);
        if (reason.IsFailure)
        {
            return reason.Error;
        }

        if (user.AccountType == AccountType.Merchant
            && await stores.FindByOwnerAsync(command.UserId, cancellationToken).ConfigureAwait(false) is { IsClosed: false } store)
        {
            return UserErrors.OwnsStore(store.StoreNumber);
        }

        // Open purchase or booking requests (on hold included) must be cancelled by the team first: closing is final.
        var open = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var requests in holds)
        {
            open[requests.Kind] = await requests.CountOpenAsync(HoldTarget.Customer(command.UserId), cancellationToken).ConfigureAwait(false);
        }

        if (open.Values.Sum() > 0)
        {
            return UserErrors.HasOpenRequests(open.GetValueOrDefault("orders"), open.GetValueOrDefault("bookings"));
        }

        var now = clock.UtcNow;
        var closed = user.Close(now);
        if (closed.IsFailure)
        {
            return closed;
        }

        var revoked = await sessions.ListActiveAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        foreach (var session in revoked)
        {
            session.Revoke(SessionRevokeReason.AccountDisabled, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var session in revoked)
        {
            sessionValidator.Forget(session.Id);
        }

        await audit.RecordAsync(
            AuditActions.UserClosed, nameof(User), command.UserId.ToString(), UserAdmin.Details(reason.Value, null),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

/// <summary><see cref="IMerchantSearch"/> for Stores.</summary>
public sealed class MerchantSearch(IUserQueries queries) : IMerchantSearch
{
    public async Task<PagedList<MerchantAccount>> SearchAsync(
        string? search,
        IReadOnlyCollection<Guid> excludeUserIds,
        PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(excludeUserIds);
        ArgumentNullException.ThrowIfNull(page);

        var rows = await queries.ListAsync(
            AccountType.Merchant, null, UserAdmin.Search(search), excludeUserIds, page, cancellationToken).ConfigureAwait(false);
        return rows.Map(r => new MerchantAccount(
            r.Id, r.DisplayName, r.Email, r.Phone, (AccountState)(int)r.Status, r.EmailConfirmed, r.CreatedAtUtc));
    }
}
