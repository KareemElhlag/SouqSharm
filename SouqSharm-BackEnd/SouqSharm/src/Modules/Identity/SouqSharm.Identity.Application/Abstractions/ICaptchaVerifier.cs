namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>
/// Bot check for public forms (registration). Today's implementation accepts everything;
/// plugging in Cloudflare Turnstile or reCAPTCHA later is a new implementation, no handler change.
/// </summary>
public interface ICaptchaVerifier
{
    Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default);
}
