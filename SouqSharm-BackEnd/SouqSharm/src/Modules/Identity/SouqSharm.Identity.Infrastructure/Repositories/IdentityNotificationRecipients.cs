using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Identity.Infrastructure.Repositories;

/// <summary>Identity owns accounts, so it tells the notification engine where a user is reached and in which language.</summary>
internal sealed class IdentityNotificationRecipients(AccountsDbContext context) : INotificationRecipientDirectory
{
    public async Task<NotificationRecipient?> FindAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var id = new UserId(userId);
        var user = await context.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.Email, u.PhoneNumber, u.PreferredLanguage })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return user is null ? null : new NotificationRecipient(userId, user.Email?.Value, user.PhoneNumber?.Value, user.PreferredLanguage);
    }
}
