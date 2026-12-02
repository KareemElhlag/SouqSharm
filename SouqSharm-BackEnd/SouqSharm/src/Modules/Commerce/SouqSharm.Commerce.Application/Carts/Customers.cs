using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Commerce.Application.Carts;

/// <summary>Only active customer accounts have a cart and buy (a suspended account cannot check out).</summary>
internal static class Customers
{
    public static async Task<Result<AccountInfo>> CheckAsync(IAccountDirectory accounts, Guid customerId, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(customerId, cancellationToken).ConfigureAwait(false);
        if (account is null || account.Kind != AccountKind.Individual)
        {
            return CommerceErrors.NotCustomer;
        }

        return account.IsActive ? account : CommerceErrors.CustomerInactive;
    }
}
