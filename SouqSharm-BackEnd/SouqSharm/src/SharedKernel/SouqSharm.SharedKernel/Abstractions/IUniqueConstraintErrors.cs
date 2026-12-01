using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Turns a violated unique index/constraint (database name) into the module's own error, e.g. "ux_users_email" →
/// ID.User.EmailTaken on field "email". Modules register their entries at startup; an unmapped constraint becomes
/// GEN.Duplicate. This is the only place unique violations are translated: modules never catch them.
/// </summary>
public interface IUniqueConstraintErrors
{
    /// <summary>The module error for <paramref name="constraintName"/>, or null when nobody mapped it.</summary>
    Error? Find(string constraintName);
}
