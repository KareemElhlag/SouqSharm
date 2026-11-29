using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Api.Shared.Security;

/// <summary>
/// <see cref="ICurrentUser"/> and <see cref="ICurrentBusiness"/> read from the authenticated request's claims.
/// For a store account the business is the store itself (the store is the account).
/// </summary>
public sealed class ClaimsCurrentUser(IHttpContextAccessor accessor) : ICurrentUser, ICurrentBusiness
{
    private System.Security.Claims.ClaimsPrincipal? Principal =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirst(SouqClaimTypes.Subject)?.Value, out var id) ? id : null;

    public bool IsAuthenticated => Principal is not null;

    public LanguageCode PreferredLanguage =>
        LanguageCodeExtensions.TryParseIsoCode(Principal?.FindFirst(SouqClaimTypes.Language)?.Value, out var language)
            ? language
            : LanguageCode.English;

    public Guid? SessionId =>
        Guid.TryParse(Principal?.FindFirst(SouqClaimTypes.SessionId)?.Value, out var id) ? id : null;

    public string? AccountType => Principal?.FindFirst(SouqClaimTypes.AccountType)?.Value;

    public Guid? BusinessId => AccountType == SouqClaimTypes.AccountTypeStore ? UserId : null;
}
