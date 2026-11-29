using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.SharedKernel.Results;

/// <summary>
/// Groups several validation errors into one failure (catalog key GEN.Validation).
/// Each inner error should carry its <see cref="Error.Field"/>.
/// </summary>
public sealed record ValidationError : Error
{
    public ValidationError(IEnumerable<Error> errors)
        : base(SharedKernelErrorCodes.General.Validation)
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = errors.ToArray();
    }

    public IReadOnlyList<Error> Errors { get; }

    public static ValidationError FromResults(IEnumerable<Result> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return new ValidationError(results.Where(r => r.IsFailure).Select(r => r.Error));
    }

    public bool Equals(ValidationError? other) =>
        other is not null && base.Equals(other) && Errors.SequenceEqual(other.Errors);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(base.GetHashCode());
        foreach (var error in Errors)
        {
            hash.Add(error);
        }

        return hash.ToHashCode();
    }
}
