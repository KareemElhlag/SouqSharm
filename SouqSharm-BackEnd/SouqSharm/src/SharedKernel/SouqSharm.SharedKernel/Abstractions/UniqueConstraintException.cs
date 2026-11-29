namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// A save broke a unique constraint (e.g. two requests registered the same email at the same moment).
/// Thrown by the unit of work instead of the provider exception, so the application can map
/// <see cref="ConstraintName"/> to a business error without knowing the database.
/// </summary>
public sealed class UniqueConstraintException : Exception
{
    public UniqueConstraintException()
        : base("A unique constraint was violated.")
    {
        ConstraintName = string.Empty;
    }

    public UniqueConstraintException(string message)
        : base(message)
    {
        ConstraintName = string.Empty;
    }

    public UniqueConstraintException(string message, Exception innerException)
        : base(message, innerException)
    {
        ConstraintName = string.Empty;
    }

    public UniqueConstraintException(string constraintName, string message, Exception innerException)
        : base(message, innerException)
    {
        ConstraintName = constraintName;
    }

    /// <summary>Database name of the violated unique index/constraint (empty when the provider does not say).</summary>
    public string ConstraintName { get; }
}
