using SouqSharm.Identity.Application.Abstractions;

namespace SouqSharm.Identity.Infrastructure.Security;

/// <summary>Placeholder until a CAPTCHA provider is chosen: every request passes (rate limiting still applies).</summary>
internal sealed class DisabledCaptchaVerifier : ICaptchaVerifier
{
    public Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default) => Task.FromResult(true);
}
