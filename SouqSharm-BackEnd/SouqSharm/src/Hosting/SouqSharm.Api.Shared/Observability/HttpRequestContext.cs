using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Api.Shared.Observability;

/// <summary><see cref="IRequestContext"/> from the current HTTP request (client IP already corrected by trusted proxies).</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => accessor.HttpContext?.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent ? agent : null;
}
