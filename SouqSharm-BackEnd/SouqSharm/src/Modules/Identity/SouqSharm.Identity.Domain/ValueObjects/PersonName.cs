using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.ValueObjects;

public sealed class PersonName : ValueObject
{
    public const int MaxLength = 100;

    private PersonName(string firstName, string lastName)
    {
        FirstName = firstName;
        LastName = lastName;
    }

    public string FirstName { get; }

    public string LastName { get; }

    public string FullName => $"{FirstName} {LastName}";

    public static Result<PersonName> Create(string? firstName, string? lastName)
    {
        var first = firstName?.Trim();
        var last = lastName?.Trim();

        if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(last)
            || first.Length > MaxLength || last.Length > MaxLength)
        {
            return ValueObjectErrors.InvalidName(MaxLength);
        }

        if (TextRules.HasUnsafeCharacters(first) || TextRules.HasUnsafeCharacters(last))
        {
            return ValueObjectErrors.InvalidCharacters;
        }

        return new PersonName(first, last);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return FirstName;
        yield return LastName;
    }
}
