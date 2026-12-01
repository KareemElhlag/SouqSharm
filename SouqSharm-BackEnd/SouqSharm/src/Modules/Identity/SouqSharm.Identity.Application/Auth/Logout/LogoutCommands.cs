using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Auth.Logout;

/// <summary>
/// End one of the user's sessions: the current one (logout) or another device (from the sessions list).
/// Built by the controller from the token's claims, never from the body.
/// </summary>
public sealed record EndSessionCommand(Guid UserId, Guid SessionId, SessionRevokeReason Reason) : ICommand;

/// <summary>Log out everywhere: every active session of the user.</summary>
public sealed record EndAllSessionsCommand(Guid UserId) : ICommand;

internal sealed class EndSessionHandler(
    ISessionRepository sessions,
    IIdentityUnitOfWork unitOfWork,
    ISessionValidator sessionValidator,
    IAuditLog audit,
    IClock clock) : ICommandHandler<EndSessionCommand>
{
    public async Task<Result> HandleAsync(EndSessionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var session = await sessions.GetByIdAsync(new SessionId(command.SessionId), cancellationToken).ConfigureAwait(false);

        // Another user's session id is answered exactly like an unknown one.
        if (session is null || session.UserId != new UserId(command.UserId))
        {
            return SessionErrors.SessionNotFound;
        }

        session.Revoke(command.Reason, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        sessionValidator.Forget(session.Id);
        await audit.RecordAsync(
            AuditActions.SessionRevoked, "UserSession", session.Id.Value.ToString(),
            new Dictionary<string, string?> { ["reason"] = command.Reason.ToString() },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class EndAllSessionsHandler(
    ISessionRepository sessions,
    IIdentityUnitOfWork unitOfWork,
    ISessionValidator sessionValidator,
    IClock clock) : ICommandHandler<EndAllSessionsCommand>
{
    public async Task<Result> HandleAsync(EndAllSessionsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = clock.UtcNow;
        var active = await sessions.ListActiveAsync(new UserId(command.UserId), now, cancellationToken).ConfigureAwait(false);
        foreach (var session in active)
        {
            session.Revoke(SessionRevokeReason.LogoutAll, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var session in active)
        {
            sessionValidator.Forget(session.Id);
        }

        return Result.Success();
    }
}
