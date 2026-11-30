using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;

public interface INotificationCenterUnitOfWork : IUnitOfWork;

public interface INotificationRepository
{
    void Add(Notification notification);

    /// <summary>Null when it does not exist or belongs to someone else (the caller cannot tell which).</summary>
    Task<Notification?> GetForUserAsync(Guid notificationId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Newest first.</summary>
    Task<PagedList<Notification>> ListForUserAsync(Guid userId, bool unreadOnly, PageRequest page, CancellationToken cancellationToken = default);

    Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>One statement; returns how many were marked.</summary>
    Task<int> MarkAllReadAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);
}

public interface IOutboxRepository
{
    void Add(OutboxMessage message);
}

/// <summary>Wakes the outbox dispatcher right away (instead of waiting for its next poll) after messages were saved.</summary>
public interface IOutboxSignal
{
    void Notify();
}
