using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
}

internal sealed class FakeStores : IStoreRepository
{
    public List<Store> Items { get; } = [];

    public Task<Store?> GetByIdAsync(StoreId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(s => s.Id == id));

    public void Add(Store aggregate) => Items.Add(aggregate);

    public void Remove(Store aggregate) => Items.Remove(aggregate);

    public Task<Store?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(s => s.Owner?.UserId == userId));

    public Task<bool> IsOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Any(s => s.Owner?.UserId == userId));

    public Task<IReadOnlyList<Store>> ListByIdsAsync(IReadOnlyCollection<StoreId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Store>>(Items.Where(s => ids.Contains(s.Id)).ToList());
}

internal sealed class FakeCategories : IStoreCategoryRepository
{
    public List<StoreCategory> Items { get; } = [];

    public Task<StoreCategory?> GetByIdAsync(StoreCategoryId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public void Add(StoreCategory aggregate) => Items.Add(aggregate);

    public void Remove(StoreCategory aggregate) => Items.Remove(aggregate);

    public Task<IReadOnlyList<StoreCategory>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoreCategory>>(Items.ToList());
}

internal sealed class FakeSequence : IStoreNumberSequence
{
    private long _next = 100_000;

    public Task<long> NextAsync(CancellationToken cancellationToken = default) => Task.FromResult(++_next);
}

/// <summary>Runs the operation directly. <see cref="FailCommit"/> simulates a commit that loses a conflict.</summary>
internal sealed class FakeUnitOfWork : IStoresUnitOfWork
{
    public int Saves { get; private set; }

    public bool FailCommit { get; set; }

    /// <summary>Runs when <see cref="FailCommit"/> fails the commit (before the caller sees the failure).</summary>
    public Action? OnFailedCommit { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.FromResult(1);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var result = await operation(cancellationToken).ConfigureAwait(false);
        if (FailCommit && result is Result { IsSuccess: true } && Result.Failure(new Error("GEN.Conflict")) is TResult failed)
        {
            OnFailedCommit?.Invoke();
            return failed;
        }

        return result;
    }

    public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
    {
    }

    public Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        where TEntity : class => Task.CompletedTask;

    public Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class => Task.CompletedTask;
}

internal sealed class FakeAccounts : IAccountDirectory, IAccountSuspension
{
    public Dictionary<Guid, AccountInfo> Items { get; } = [];

    public List<string> Calls { get; } = [];

    public Error? SuspendFails { get; set; }

    public Task<AccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.GetValueOrDefault(userId));

    public Task<Result> SuspendAsync(Guid userId, string reason, Guid actorId, CancellationToken cancellationToken = default)
    {
        Calls.Add($"suspend:{userId}");
        if (SuspendFails is not null)
        {
            return Task.FromResult(Result.Failure(SuspendFails));
        }

        Items[userId] = Items[userId] with { State = AccountState.Suspended };
        return Task.FromResult(Result.Success());
    }

    /// <summary>The reactivation (the undo of suspend-all) returns this error.</summary>
    public Error? ReactivateFails { get; set; }

    /// <summary>The reactivation throws (the Identity database is down).</summary>
    public bool ReactivateThrows { get; set; }

    public Task<Result> ReactivateAsync(Guid userId, Guid actorId, CancellationToken cancellationToken = default)
    {
        Calls.Add($"reactivate:{userId}");
        if (ReactivateThrows)
        {
            throw new InvalidOperationException("identity down");
        }

        if (ReactivateFails is not null)
        {
            return Task.FromResult(Result.Failure(ReactivateFails));
        }

        Items[userId] = Items[userId] with { State = AccountState.Active };
        return Task.FromResult(Result.Success());
    }

    /// <summary><paramref name="verified"/>: the email was confirmed. <paramref name="hasEmail"/> false = phone only.</summary>
    public Guid AddMerchant(bool verified = true, AccountState state = AccountState.Active, AccountKind kind = AccountKind.Merchant, bool hasEmail = true)
    {
        var id = Guid.CreateVersion7();
        Items[id] = new AccountInfo(id, kind, state, verified && hasEmail, "Mona Hassan", "en", hasEmail, hasEmail && verified);
        return id;
    }
}

internal static class Data
{
    public static readonly Guid Staff = Guid.Parse("0197b000-0000-7000-8000-0000000000aa");
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    public static StoreCategory Restaurants() =>
        StoreCategory.Create("restaurant", LocalizedText.Create(LanguageCode.Arabic, "مطاعم").Value, false, StoreCapabilities.Products | StoreCapabilities.Restaurants).Value;

    public static Store Draft(StoreCategory? category = null, long number = 100_500) =>
        Store.Create(
            StoreNumber.From(number).Value,
            category ?? Restaurants(),
            Currency.EGP,
            StoreProfile.Create(LanguageCode.Arabic, LocalizedText.Create(LanguageCode.Arabic, "مطعم").Value, null).Value,
            Staff,
            Now).Value;

    /// <summary>Active store owned by <paramref name="ownerId"/>.</summary>
    public static Store Active(Guid ownerId)
    {
        var store = Draft();
        var all = LocalizedText.Create(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Arabic] = "مطعم",
            [LanguageCode.English] = "Restaurant",
            [LanguageCode.Russian] = "Ресторан",
        }).Value;
        store.ApproveProfileEdit(store.PendingProfileEdit!.Id, StoreProfile.Create(LanguageCode.Arabic, all, null).Value, LanguageCode.Defaults, Staff, Now);
        store.LinkOwner(ownerId, Staff, Now);
        store.Activate(Staff, Now);
        store.ClearDomainEvents();
        return store;
    }
}

/// <summary>The storage as seen by Stores: which keys exist for whom, what was claimed and released.</summary>
internal sealed class FakeFiles : IStoredObjects
{
    public Dictionary<string, Guid> Uploads { get; } = [];

    public List<string> Claimed { get; } = [];

    public List<string> Released { get; } = [];

    public string Upload(Guid owner, string key)
    {
        Uploads[key] = owner;
        return key;
    }

    public Task<Result> ClaimAsync(string key, Guid ownerId, string purpose, CancellationToken cancellationToken = default)
    {
        if (!Uploads.TryGetValue(key, out var owner))
        {
            return Task.FromResult(Result.Failure(new Error("STG.File.NotFound")));
        }

        if (owner != ownerId)
        {
            return Task.FromResult(Result.Failure(new Error("STG.File.NotOwner")));
        }

        Claimed.Add(key);
        return Task.FromResult(Result.Success());
    }

    public Task ReleaseAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        Released.AddRange(keys);
        return Task.CompletedTask;
    }

    public IReadOnlyDictionary<string, string> ReadUrls(IReadOnlyCollection<string> keys) =>
        keys.ToDictionary(k => k, k => "/files/" + k, StringComparer.Ordinal);
}

internal sealed class FakeNotifications : INotificationService
{
    public List<NotificationRequest> Sent { get; } = [];

    private readonly HashSet<(string Consumer, Guid EventId)> _processed = [];

    public Task<Result> NotifyAsync(NotificationRequest request, CancellationToken cancellationToken = default)
    {
        Sent.Add(request);
        return Task.FromResult(Result.Success());
    }

    /// <summary>Mirrors the real engine: the same (consumer, event) never sends twice.</summary>
    public Task<Result> NotifyOnceAsync(
        NotificationRequest request,
        string consumer,
        Guid eventId,
        CancellationToken cancellationToken = default)
    {
        if (_processed.Add((consumer, eventId)))
        {
            Sent.Add(request);
        }

        return Task.FromResult(Result.Success());
    }
}

/// <summary>
/// Delivers a store's raised events to the notification consumers, like the outbox dispatcher does after
/// commit (ADR-0014), then clears them. Arrange-time events should be cleared by the test first, as a real
/// save would have stored and dispatched them already.
/// </summary>
internal static class NoticeDelivery
{
    public static async Task DeliverAsync(FakeNotifications notifications, FakeStores stores, params Store[] aggregates)
    {
        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents.ToList())
            {
                Task? delivery = domainEvent switch
                {
                    StoreOwnerLinked e => new StoreOwnerLinkedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreOwnerUnlinked e => new StoreOwnerUnlinkedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreSuspended e => new StoreSuspendedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreRestored e => new StoreRestoredNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreProfileEditApproved e => new StoreProfileEditApprovedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreProfileEditRejected e => new StoreProfileEditRejectedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreMediaApproved e => new StoreMediaApprovedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    StoreMediaRejected e => new StoreMediaRejectedNotificationHandler(notifications, stores).HandleAsync(e, CancellationToken.None),
                    _ => null,
                };
                if (delivery is not null)
                {
                    await delivery;
                }
            }

            aggregate.ClearDomainEvents();
        }
    }
}

/// <summary>Commerce/Bookables as seen by Stores: records which requests were held or released.</summary>
internal sealed class FakeHolds : IOpenRequestHolds
{
    public List<string> Calls { get; } = [];

    public string Kind => "orders";

    public Task<int> CountOpenAsync(HoldTarget target, CancellationToken cancellationToken = default) => Task.FromResult(0);

    public Task<int> HoldAsync(HoldTarget target, string reason, Guid actorId, CancellationToken cancellationToken = default)
    {
        Calls.Add($"hold {target.Subject} {target.Id} {reason}");
        return Task.FromResult(1);
    }

    public Task<int> ReleaseAsync(HoldTarget target, Guid actorId, CancellationToken cancellationToken = default)
    {
        Calls.Add($"release {target.Subject} {target.Id}");
        return Task.FromResult(1);
    }
}

internal sealed class FakeCompensationLog : IStoresCompensationLog
{
    public List<string> Entries { get; } = [];

    public void Undone(string operation, Guid storeId, Guid ownerId, string cause) =>
        Entries.Add($"undone {operation} {cause}");

    public void UndoFailed(string operation, Guid storeId, Guid ownerId, string cause, string failure, Exception? exception) =>
        Entries.Add($"FAILED {operation} {cause} {failure}");
}
