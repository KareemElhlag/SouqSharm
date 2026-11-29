using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Sessions;

/// <summary>The signed-in devices of the current user ("where am I logged in?").</summary>
public sealed record ListMySessionsQuery(Guid UserId, Guid CurrentSessionId) : IQuery<IReadOnlyList<SessionView>>;

public sealed record SessionView(
    Guid Id,
    string ClientType,
    string? DeviceName,
    string? UserAgent,
    string? IpAddress,
    DateTimeOffset SignedInAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt,
    bool IsCurrent);

internal sealed class ListMySessionsHandler(ISessionRepository sessions, IClock clock)
    : IQueryHandler<ListMySessionsQuery, IReadOnlyList<SessionView>>
{
    public async Task<Result<IReadOnlyList<SessionView>>> HandleAsync(ListMySessionsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var active = await sessions.ListActiveAsync(new UserId(query.UserId), clock.UtcNow, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SessionView> views = active
            .OrderByDescending(s => s.LastSeenAtUtc)
            .Select(s => new SessionView(
                s.Id.Value,
                s.ClientType.ToString().ToLowerInvariant(),
                s.DeviceName,
                s.UserAgent,
                s.IpAddress,
                s.AuthenticatedAtUtc,
                s.LastSeenAtUtc,
                s.ExpiresAtUtc,
                s.Id.Value == query.CurrentSessionId))
            .ToList();
        return Result.Success(views);
    }
}
