using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>One module mapping: database constraint name → the module's error. Register with <c>AddUniqueConstraintError</c>.</summary>
public sealed record UniqueConstraintError(string ConstraintName, Error Error);

/// <summary>All mappings registered by the modules (singleton).</summary>
internal sealed class UniqueConstraintErrors(IEnumerable<UniqueConstraintError> mappings) : IUniqueConstraintErrors
{
    private readonly Dictionary<string, Error> _errors = mappings.ToDictionary(m => m.ConstraintName, m => m.Error, StringComparer.Ordinal);

    public Error? Find(string constraintName) => _errors.GetValueOrDefault(constraintName);
}
