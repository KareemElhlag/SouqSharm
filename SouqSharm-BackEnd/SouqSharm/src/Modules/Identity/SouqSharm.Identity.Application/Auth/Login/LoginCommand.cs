using System.Text.Json.Serialization;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Application.Auth.Login;

/// <summary>
/// Body of POST /api/identity/auth/login. <see cref="Identifier"/> is the email or the phone number (any format).
/// <see cref="ClientType"/>: "web" (tokens in HttpOnly cookies) or "mobile" (tokens in the body).
/// </summary>
public sealed record LoginCommand(
    string Identifier,
    string Password,
    string ClientType,
    string? DeviceName = null) : ICommand<AuthResult>
{
    /// <summary>Filled by the controller from the connection (IP, User-Agent); never read from the body.</summary>
    [JsonIgnore]
    public ClientDevice Device { get; init; } = new(null, null);

    public override string ToString() => $"{nameof(LoginCommand)} {{ ClientType = {ClientType} }}";

    internal static bool TryParseClientType(string? value, out ClientType clientType)
    {
        switch (value?.Trim().ToUpperInvariant())
        {
            case "WEB":
                clientType = Domain.Sessions.ClientType.Web;
                return true;
            case "MOBILE":
                clientType = Domain.Sessions.ClientType.Mobile;
                return true;
            default:
                clientType = default;
                return false;
        }
    }
}
