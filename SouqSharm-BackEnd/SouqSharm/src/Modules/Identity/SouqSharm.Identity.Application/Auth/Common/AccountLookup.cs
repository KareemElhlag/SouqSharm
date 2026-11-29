using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>Finds an account from what the user typed: contains "@" → email, otherwise a phone number in any format.</summary>
public sealed class AccountLookup(IUserRepository users, IPhoneNumberParser phoneParser)
{
    public async Task<(User? User, bool ByEmail)> FindAsync(string? identifier, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return (null, false);
        }

        if (identifier.Contains('@', StringComparison.Ordinal))
        {
            var email = Email.Create(identifier);
            return (email.IsSuccess ? await users.GetByEmailAsync(email.Value, cancellationToken).ConfigureAwait(false) : null, true);
        }

        var phone = phoneParser.Parse(identifier);
        return (phone.IsSuccess ? await users.GetByPhoneAsync(phone.Value, cancellationToken).ConfigureAwait(false) : null, false);
    }
}
