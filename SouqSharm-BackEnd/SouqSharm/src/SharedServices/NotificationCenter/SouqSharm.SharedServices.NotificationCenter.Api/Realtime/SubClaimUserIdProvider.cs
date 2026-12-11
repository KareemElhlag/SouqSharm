using Microsoft.AspNetCore.SignalR;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedServices.NotificationCenter.Api.Realtime;

/// <summary>
/// Who a hub connection belongs to: the <c>sub</c> claim of the validated JWT — the same identity every
/// controller reads through ICurrentUser. SignalR's default provider looks for ClaimTypes.NameIdentifier,
/// which SouqSharm tokens never carry (MapInboundClaims is off and NameClaimType is <c>sub</c>), so without
/// this, <c>Clients.User(userId)</c> would silently reach nobody. The value is never taken from the client:
/// no query, header or hub argument can name another user.
/// </summary>
public sealed class SubClaimUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var subject = connection.User?.FindFirst(SouqClaimTypes.Subject)?.Value;
        return Guid.TryParse(subject, out var userId) ? userId.ToString() : null;
    }
}
