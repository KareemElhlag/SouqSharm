using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Staff;

/// <summary>
/// An internal team account (table identity.staff_members). Created by the team, never self-registered, so the email
/// counts as confirmed. What it may do is the list of <see cref="StaffPermissions"/> it holds, read live on every request.
/// </summary>
public sealed class StaffMember : User
{
    private List<string> _permissions = [];

    private StaffMember(UserId id, Email email, PhoneNumber phoneNumber, string passwordHash, LanguageCode language, string displayName)
        : base(id, AccountType.Staff, email, phoneNumber, passwordHash, language)
    {
        DisplayName = displayName;
    }

    /// <summary>Required by EF Core.</summary>
    private StaffMember()
    {
        DisplayName = string.Empty;
    }

    public string DisplayName { get; private set; }

    public IReadOnlyList<string> Permissions => _permissions;

    public static Result<StaffMember> Create(
        Email email,
        PhoneNumber phoneNumber,
        string passwordHash,
        PersonName name,
        LanguageCode language,
        IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(name);

        var member = new StaffMember(UserId.New(), email, phoneNumber, passwordHash, language, $"{name.FirstName} {name.LastName}");
        var set = member.SetPermissions(permissions);
        if (set.IsFailure)
        {
            return set.Error;
        }

        member.ConfirmEmail();
        return member;
    }

    /// <summary>Replaces the whole list. Unknown names are refused; duplicates are dropped.</summary>
    public Result SetPermissions(IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);

        var list = permissions.Select(p => p?.Trim() ?? string.Empty).Distinct(StringComparer.Ordinal).ToList();
        var unknown = list.FirstOrDefault(p => !StaffPermissions.IsKnown(p));
        if (unknown is not null)
        {
            return StaffErrors.UnknownPermission(unknown);
        }

        _permissions = list.Order(StringComparer.Ordinal).ToList();
        return Result.Success();
    }

    public bool Has(string permission) => _permissions.Contains(permission, StringComparer.Ordinal);
}
