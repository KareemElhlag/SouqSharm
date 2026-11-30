using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedServices.Contracts.Notifications;

/// <summary>
/// Where the notification engine finds a user's addresses and language. Implemented by the module that owns accounts
/// (Identity), so the engine never depends on it.
/// </summary>
public interface INotificationRecipientDirectory
{
    Task<NotificationRecipient?> FindAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <param name="Email">Null when the account has none (the email channel is then skipped).</param>
/// <param name="PhoneNumber">E.164, or null.</param>
public sealed record NotificationRecipient(Guid UserId, string? Email, string? PhoneNumber, LanguageCode Language);
