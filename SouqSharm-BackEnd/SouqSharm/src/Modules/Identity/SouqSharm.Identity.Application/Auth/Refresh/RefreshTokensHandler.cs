using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Auth.Refresh;

/// <summary>
/// Rotation with reuse detection (OAuth 2.0 Security BCP): every refresh token works once.
/// <list type="bullet">
/// <item>Unknown token → 401.</item>
/// <item>Already used, within the grace window (parallel tabs) → 409, nothing revoked.</item>
/// <item>Already used, later → the session is revoked (someone holds a copy) → 401 for everyone.</item>
/// <item>Session ended, token expired, password changed, account disabled → session revoked → 401.</item>
/// <item>Two requests racing with the same unused token: the database lets one win (concurrency token on used_at).</item>
/// </list>
/// </summary>
internal sealed class RefreshTokensHandler(
    IRefreshTokenRepository refreshTokens,
    ISessionRepository sessions,
    IUserRepository users,
    IIdentityUnitOfWork unitOfWork,
    ISessionValidator sessionValidator,
    SessionIssuer sessionIssuer,
    AuthSettings settings,
    IAuditLog audit,
    IClock clock) : ICommandHandler<RefreshTokensCommand, AuthResult>
{
    public async Task<Result<AuthResult>> HandleAsync(RefreshTokensCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.RefreshToken) || command.RefreshToken.Length > 200)
        {
            return Result.Failure<AuthResult>(SessionErrors.InvalidRefreshToken);
        }

        var stored = await refreshTokens.GetByHashAsync(RefreshTokenCodec.Hash(command.RefreshToken), cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return Result.Failure<AuthResult>(SessionErrors.InvalidRefreshToken);
        }

        var session = await sessions.GetByIdAsync(stored.SessionId, cancellationToken).ConfigureAwait(false);
        var now = clock.UtcNow;
        if (session is null || !session.IsActive(now))
        {
            return Result.Failure<AuthResult>(SessionErrors.SessionExpired);
        }

        if (stored.IsUsed)
        {
            if (now - stored.UsedAtUtc!.Value <= settings.RefreshReuseGrace)
            {
                return Result.Failure<AuthResult>(SessionErrors.RefreshTokenAlreadyUsed);
            }

            return await EndAsync(session, SessionRevokeReason.RefreshTokenReused, SessionErrors.RefreshTokenReused, now, cancellationToken).ConfigureAwait(false);
        }

        if (stored.IsExpired(now))
        {
            return await EndAsync(session, SessionRevokeReason.Logout, SessionErrors.SessionExpired, now, cancellationToken).ConfigureAwait(false);
        }

        var user = await users.GetByIdAsync(session.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null || user.EnsureCanSignIn(now).IsFailure)
        {
            return await EndAsync(session, SessionRevokeReason.AccountDisabled, SessionErrors.SessionExpired, now, cancellationToken).ConfigureAwait(false);
        }

        if (!session.IsValidFor(user, now))
        {
            return await EndAsync(session, SessionRevokeReason.SecurityStampChanged, SessionErrors.SessionExpired, now, cancellationToken).ConfigureAwait(false);
        }

        session.Touch(command.Device, now);
        var result = sessionIssuer.Issue(user, session, now, replacing: stored);

        // One rotation per token: if a parallel request used it first, this save conflicts (row versions) and the answer
        // is RefreshTokenAlreadyUsed, not a retry (a retry would see the used token and could end the session).
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success(result);
            },
            new TransactionOptions { RetryOnConflict = false, ConflictError = SessionErrors.RefreshTokenAlreadyUsed },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AuthResult>> EndAsync(
        UserSession session,
        SessionRevokeReason reason,
        Error error,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var attempt = 0;
        var ended = await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                if (attempt++ > 0)
                {
                    await unitOfWork.ReloadAsync(session, ct).ConfigureAwait(false);
                }

                session.Revoke(reason, now);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (ended.IsFailure)
        {
            return Result.Failure<AuthResult>(ended.Error);
        }

        sessionValidator.Forget(session.Id);
        await audit.RecordAsync(
            reason == SessionRevokeReason.RefreshTokenReused ? AuditActions.RefreshTokenReused : AuditActions.SessionRevoked,
            "UserSession", session.Id.Value.ToString(),
            new Dictionary<string, string?> { ["reason"] = reason.ToString() },
            actorUserId: session.UserId.Value, cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Failure<AuthResult>(error);
    }
}
