using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Common;

/// <summary>
/// In-app notices to the owner of a product's store after a team decision. Best effort, like the booking notices:
/// a failure (store lookup or sending) never undoes the decision, which is already saved.
/// </summary>
internal static class ListingNotices
{
    public static async Task ToStoreOwnerAsync(
        INotificationService notifications,
        IStoreDirectory stores,
        Guid storeId,
        string templateKey,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken)
    {
        try
        {
            var store = await stores.GetAsync(storeId, cancellationToken).ConfigureAwait(false);
            if (store?.OwnerUserId is { } owner)
            {
                await notifications.NotifyAsync(new NotificationRequest(owner, templateKey, parameters), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Best effort by design; the decision itself is saved.
        }
    }

    /// <summary>The product name in the language the merchant wrote it in.</summary>
    public static string NameOf(Product product) => product.Content.Name.Get(product.Content.SourceLanguage);
}
