using System.Diagnostics.CodeAnalysis;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Read-only view of all loaded error catalogs (one *.errors.json per module).
/// Hosting uses it to turn an <see cref="Results.Error"/> key into status, type and a localized message.
/// </summary>
public interface IErrorCatalog
{
    IReadOnlyCollection<ErrorDefinition> All { get; }

    bool TryGet(string code, [NotNullWhen(true)] out ErrorDefinition? definition);
}
