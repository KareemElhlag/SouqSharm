using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// The caller of the current request. Implemented in Hosting from the auth token.
/// For time, inject <see cref="TimeProvider"/> (built into .NET) instead of a custom clock.
/// </summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsAuthenticated { get; }

    LanguageCode PreferredLanguage { get; }
}
