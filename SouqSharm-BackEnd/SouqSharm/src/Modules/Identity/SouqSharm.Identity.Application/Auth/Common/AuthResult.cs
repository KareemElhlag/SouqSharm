using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Application.Auth.Common;

/// <summary>Outcome of login/refresh. The controller decides how tokens travel (cookies for web, body for mobile).</summary>
public sealed record AuthResult(
    Guid SessionId,
    ClientType ClientType,
    AccountSummary User,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc)
{
    public override string ToString() => $"{nameof(AuthResult)} {{ SessionId = {SessionId}, User = {User.Id} }}";
}

/// <summary>Who signed in, enough for the client's header/menu without another call.</summary>
public sealed record AccountSummary(
    Guid Id,
    string AccountType,
    string DisplayName,
    string? StoreNumber,
    bool IsVerified,
    string PreferredLanguage)
{
    public static AccountSummary From(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return user switch
        {
            Store store => new(
                store.Id.Value,
                SouqClaimTypes.AccountTypeStore,
                store.StoreName.Get(store.PreferredLanguage),
                store.StoreNumber.Value,
                store.IsVerified,
                store.PreferredLanguage.ToIsoCode()),
            Individual individual => new(
                individual.Id.Value,
                SouqClaimTypes.AccountTypeIndividual,
                $"{individual.FirstName} {individual.LastName}",
                null,
                individual.IsVerified,
                individual.PreferredLanguage.ToIsoCode()),
            StaffMember staff => new(
                staff.Id.Value,
                SouqClaimTypes.AccountTypeStaff,
                staff.DisplayName,
                null,
                staff.IsVerified,
                staff.PreferredLanguage.ToIsoCode()),
            Merchant merchant => new(
                merchant.Id.Value,
                SouqClaimTypes.AccountTypeMerchant,
                merchant.DisplayName,
                null,
                merchant.IsVerified,
                merchant.PreferredLanguage.ToIsoCode()),
            _ => throw new InvalidOperationException($"Unknown account type {user.GetType().Name}."),
        };
    }
}
