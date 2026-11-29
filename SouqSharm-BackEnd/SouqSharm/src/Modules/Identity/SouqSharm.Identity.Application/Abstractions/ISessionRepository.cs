using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Abstractions;

public interface ISessionRepository : IRepository<UserSession, SessionId>
{
    /// <summary>Not revoked and not past their absolute end, oldest first.</summary>
    Task<IReadOnlyList<UserSession>> ListActiveAsync(UserId userId, DateTimeOffset now, CancellationToken cancellationToken = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    void Add(RefreshToken token);
}
