using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Merchants;

/// <summary>
/// A person who runs a store (table identity.merchants). Signs up alone and can do nothing on /api/merchant until the
/// team links the account to a store in the Stores module (one merchant, one store). The store itself is not here.
/// </summary>
public sealed class Merchant : User
{
    private Merchant(UserId id, Email? email, PhoneNumber? phoneNumber, string passwordHash, LanguageCode language, PersonName name)
        : base(id, AccountType.Merchant, email, phoneNumber, passwordHash, language)
    {
        FirstName = name.FirstName;
        LastName = name.LastName;
    }

    /// <summary>Required by EF Core.</summary>
    private Merchant()
    {
        FirstName = string.Empty;
        LastName = string.Empty;
    }

    public string FirstName { get; private set; }

    public string LastName { get; private set; }

    public string DisplayName => $"{FirstName} {LastName}";

    /// <summary>Email or phone, at least one (decision: the merchant's phone is optional).</summary>
    public static Result<Merchant> Register(Email? email, PhoneNumber? phoneNumber, string passwordHash, PersonName name, LanguageCode language, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (email is null && phoneNumber is null)
        {
            return UserErrors.ContactRequired;
        }

        var merchant = new Merchant(UserId.New(), email, phoneNumber, passwordHash, language, name);
        merchant.Raise(new MerchantRegistered(merchant.Id, now));
        return merchant;
    }

    public void Rename(PersonName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        FirstName = name.FirstName;
        LastName = name.LastName;
    }
}

public sealed record MerchantRegistered(UserId MerchantId, DateTimeOffset At) : DomainEvent(At);
