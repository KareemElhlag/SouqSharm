using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

/// <summary>
/// Notification engine tables in schema "notifications": the in-app inbox and the outbox (delivery log). A notification
/// sent inside another module's transaction is saved in that transaction (IJoinsAmbientTransaction): both or neither.
/// </summary>
public sealed class NotificationCenterDbContext(DbContextOptions<NotificationCenterDbContext> options)
    : ModuleDbContext(options), INotificationCenterUnitOfWork, IJoinsAmbientTransaction
{
    public const string SchemaName = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override string Schema => SchemaName;
}
