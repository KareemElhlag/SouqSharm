using System.Text.Json.Serialization;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Application.Auth.Refresh;

/// <summary>
/// Body of POST /api/identity/auth/refresh (mobile). Web clients send no body: the controller reads the refresh cookie.
/// </summary>
public sealed record RefreshTokensCommand(string? RefreshToken) : ICommand<AuthResult>
{
    [JsonIgnore]
    public ClientDevice Device { get; init; } = new(null, null);

    public override string ToString() => nameof(RefreshTokensCommand);
}
