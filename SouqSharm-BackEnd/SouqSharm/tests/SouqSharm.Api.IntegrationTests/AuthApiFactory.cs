namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// Auth tests sign in many times from one client and need reuse detection without the parallel-tab grace window.
/// </summary>
public sealed class AuthApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Identity:Auth:RefreshReuseGraceSeconds", "0"),
    ];
}
