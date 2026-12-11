namespace SouqSharm.Api.Shared.Security;

/// <summary>
/// The realtime notifications hub address and the one place a bearer token may arrive in the query string.
/// Browsers cannot set an Authorization header on a WebSocket, so SignalR clients send the access token as
/// <c>?access_token=</c> (accessTokenFactory). That is accepted <b>only</b> under the hub path — never for the
/// REST API — and the token still goes through the full JWT validation (signature, issuer, audience, lifetime,
/// active session). Web clients on the same site keep using the access cookie; mobile clients may send the
/// Authorization header on negotiate instead. The hub path lives here because Identity (which reads the token)
/// and NotificationCenter (which maps the hub) must agree on it without depending on each other.
/// </summary>
public static class HubAccessToken
{
    /// <summary>Where the notifications hub is mapped (negotiate and WebSocket live under it).</summary>
    public const string NotificationsHubPath = "/hubs/notifications";

    /// <summary>
    /// The query-string access token for a hub request, or null when this is not a hub request or carries none.
    /// </summary>
    public static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Path.StartsWithSegments(NotificationsHubPath))
        {
            return null;
        }

        var token = request.Query["access_token"].ToString();
        return string.IsNullOrEmpty(token) ? null : token;
    }
}
