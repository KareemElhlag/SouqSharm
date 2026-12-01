using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Domain.Errors;
using SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Inbox;

public sealed record NotificationView(Guid Id, string Type, string Title, string Body, string? Data, DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc)
{
    public static NotificationView From(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return new(notification.Id, notification.TemplateKey, notification.Title, notification.Body, notification.Data, notification.CreatedAtUtc, notification.ReadAtUtc);
    }
}

/// <summary>The signed-in user's notifications, newest first.</summary>
public sealed record ListMyNotificationsQuery(Guid UserId, bool UnreadOnly, int Page = 1, int PageSize = 20) : IQuery<PagedList<NotificationView>>
{
    public const int MaxPageSize = 50;
}

public sealed record CountMyUnreadNotificationsQuery(Guid UserId) : IQuery<int>;

public sealed record MarkNotificationReadCommand(Guid UserId, Guid NotificationId) : ICommand;

public sealed record MarkAllNotificationsReadCommand(Guid UserId) : ICommand;

internal sealed class ListMyNotificationsHandler(INotificationRepository notifications) : IQueryHandler<ListMyNotificationsQuery, PagedList<NotificationView>>
{
    public async Task<Result<PagedList<NotificationView>>> HandleAsync(ListMyNotificationsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, Math.Min(query.PageSize, ListMyNotificationsQuery.MaxPageSize));
        var list = await notifications.ListForUserAsync(query.UserId, query.UnreadOnly, page, cancellationToken).ConfigureAwait(false);
        return list.Map(NotificationView.From);
    }
}

internal sealed class CountMyUnreadNotificationsHandler(INotificationRepository notifications) : IQueryHandler<CountMyUnreadNotificationsQuery, int>
{
    public async Task<Result<int>> HandleAsync(CountMyUnreadNotificationsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await notifications.CountUnreadAsync(query.UserId, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class MarkNotificationReadHandler(INotificationRepository notifications, INotificationCenterUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<MarkNotificationReadCommand>
{
    public async Task<Result> HandleAsync(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // Row version: parallel marks of one notification do not fail; the loser's retry finds it read already.
        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                // Someone else's notification is answered exactly like a missing one.
                var notification = await notifications.GetForUserAsync(command.NotificationId, command.UserId, ct).ConfigureAwait(false);
                if (notification is null)
                {
                    return NotificationCenterErrors.NotificationNotFound;
                }

                if (notification.MarkRead(clock.UtcNow))
                {
                    await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                }

                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class MarkAllNotificationsReadHandler(INotificationRepository notifications, IClock clock) : ICommandHandler<MarkAllNotificationsReadCommand>
{
    public async Task<Result> HandleAsync(MarkAllNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await notifications.MarkAllReadAsync(command.UserId, clock.UtcNow, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
