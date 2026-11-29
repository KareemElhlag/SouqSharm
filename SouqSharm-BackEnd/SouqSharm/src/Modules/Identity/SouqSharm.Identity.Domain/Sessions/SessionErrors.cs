using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Sessions;

public static class SessionErrors
{
    public static readonly Error InvalidRefreshToken = new(IdentityErrorCodes.Auth.InvalidRefreshToken);
    public static readonly Error RefreshTokenReused = new(IdentityErrorCodes.Auth.RefreshTokenReused);
    public static readonly Error RefreshTokenAlreadyUsed = new(IdentityErrorCodes.Auth.RefreshTokenAlreadyUsed);
    public static readonly Error SessionExpired = new(IdentityErrorCodes.Auth.SessionExpired);
    public static readonly Error SessionNotFound = new(IdentityErrorCodes.Auth.SessionNotFound);
    public static readonly Error CsrfTokenInvalid = new(IdentityErrorCodes.Auth.CsrfTokenInvalid);
    public static readonly Error InvalidClientType = new(IdentityErrorCodes.Auth.InvalidClientType);
}
