using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Me;

/// <summary>The current account (from the database, not just the token, so it is always fresh).</summary>
public sealed record GetMeQuery(Guid UserId) : IQuery<MeResponse>;

public sealed record MeResponse(
    AccountSummary Account,
    string? Email,
    string? Phone,
    bool EmailConfirmed,
    bool PhoneConfirmed,
    string Status,
    DateTimeOffset? LastLoginAt,
    MeProfile? Profile = null);

/// <summary>A customer's own profile (individual accounts only; null for merchants and staff).</summary>
public sealed record MeProfile(string FirstName, string LastName, string? City);

internal sealed class GetMeHandler(IUserRepository users) : IQueryHandler<GetMeQuery, MeResponse>
{
    public async Task<Result<MeResponse>> HandleAsync(GetMeQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var user = await users.GetByIdAsync(new UserId(query.UserId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<MeResponse>(new Error(SharedKernel.Errors.SharedKernelErrorCodes.General.NotFound));
        }

        return MeViews.From(user);
    }
}

internal static class MeViews
{
    public static MeResponse From(User user) => new(
        AccountSummary.From(user),
        user.Email?.Value,
        user.PhoneNumber?.Value,
        user.EmailConfirmed,
        user.PhoneConfirmed,
        user.Status.ToString(),
        user.LastLoginAtUtc,
        user is Individual individual ? new MeProfile(individual.FirstName, individual.LastName, individual.City) : null);
}
