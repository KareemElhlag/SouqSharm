using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Common;

/// <summary>
/// In-app notices to the owner of a product's store after a team decision, sent inside the decision's transaction (the
/// notification engine joins it): the decision and its notice are saved together or not at all.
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
        var store = await stores.GetAsync(storeId, cancellationToken).ConfigureAwait(false);
        if (store?.OwnerUserId is { } owner)
        {
            // A failure result (recipient not found) is skipped; exceptions roll the transaction back.
            _ = await notifications.NotifyAsync(new NotificationRequest(owner, templateKey, parameters), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The product name in the language the merchant wrote it in.</summary>
    public static string NameOf(Product product) => product.Content.Name.Get(product.Content.SourceLanguage);
}
