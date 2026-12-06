using System.Reflection;
using SouqSharm.Bookables.Contracts;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.Reviews.Application.Abstractions;
using SouqSharm.Reviews.Application.Reviews;
using SouqSharm.Reviews.Domain.Errors;
using SouqSharm.Reviews.Domain.Reviews;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Reviews.UnitTests;

public sealed class ReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Staff = Guid.Parse("0197b000-0000-7000-8000-0000000000d1");

    private readonly World _world = new();

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_IsOneToFive(int rating) =>
        Assert.Equal(ReviewsErrorCodes.Review.RatingInvalid, Review.Write(ReviewTarget.Store, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), rating, null, Now).Error.Code);

    [Fact]
    public void Remove_NeedsAReason_AndBlocksEdits()
    {
        var review = Review.Write(ReviewTarget.Store, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2, "slow", Now).Value;

        Assert.Equal(ReviewsErrorCodes.Review.ReasonRequired, review.Remove(" ", Staff, Now).Error.Code);
        Assert.True(review.Remove("insults", Staff, Now).IsSuccess);
        Assert.Equal(ReviewsErrorCodes.Review.Removed, review.Edit(5, null, Now).Error.Code);
        Assert.False(review.Counts);
    }

    [Fact]
    public async Task Customer_WritesThenEdits_TheSummaryFollows()
    {
        var customer = _world.Account(AccountKind.Individual);
        var store = _world.Store();

        var first = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "store", store, 4, "good"), CancellationToken.None);
        var second = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "store", store, 2, "worse now"), CancellationToken.None);

        Assert.Equal(first.Value, second.Value);
        Assert.Equal((1, 2), _world.Summaries.Get(ReviewTarget.Store, store));
    }

    [Fact]
    public async Task OnlyActiveCustomers_Review()
    {
        var store = _world.Store();

        var merchant = await _world.Write().HandleAsync(new WriteMyReviewCommand(_world.Account(AccountKind.Merchant), "store", store, 5, null), CancellationToken.None);
        var suspended = await _world.Write().HandleAsync(new WriteMyReviewCommand(_world.Account(AccountKind.Individual, AccountState.Suspended), "store", store, 5, null), CancellationToken.None);

        Assert.Equal(ReviewsErrorCodes.Author.NotCustomer, merchant.Error.Code);
        Assert.Equal(ReviewsErrorCodes.Author.Inactive, suspended.Error.Code);
    }

    [Fact]
    public async Task HiddenProduct_OrInactiveStore_CannotBeReviewed()
    {
        var customer = _world.Account(AccountKind.Individual);
        var hidden = _world.Product(_world.Store(), visible: false);
        var closedStore = _world.Store(active: false);

        var product = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "product", hidden, 5, null), CancellationToken.None);
        var store = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "store", closedStore, 5, null), CancellationToken.None);
        var target = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "hotel", Guid.NewGuid(), 5, null), CancellationToken.None);

        Assert.Equal(ReviewsErrorCodes.Target.NotFound, product.Error.Code);
        Assert.Equal(ReviewsErrorCodes.Target.NotFound, store.Error.Code);
        Assert.Equal(ReviewsErrorCodes.Target.Invalid, target.Error.Code);
    }

    [Fact]
    public async Task TeamRemoval_LeavesTheSummary_AndBlocksANewReview()
    {
        var customer = _world.Account(AccountKind.Individual);
        var store = _world.Store();
        var id = (await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "store", store, 1, "spam"), CancellationToken.None)).Value;

        var removed = await new RemoveReviewHandler(_world.Reviews, _world.Summaries, _world.UnitOfWork, _world.Clock)
            .HandleAsync(new RemoveReviewCommand(id, "spam", Staff), CancellationToken.None);
        var again = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "store", store, 5, "ok"), CancellationToken.None);
        var withdraw = await new WithdrawMyReviewHandler(_world.Reviews, _world.Summaries, _world.UnitOfWork)
            .HandleAsync(new WithdrawMyReviewCommand(customer, "store", store), CancellationToken.None);

        Assert.True(removed.IsSuccess);
        Assert.Equal((0, 0), _world.Summaries.Get(ReviewTarget.Store, store));
        Assert.Equal(ReviewsErrorCodes.Review.Removed, again.Error.Code);
        Assert.Equal(ReviewsErrorCodes.Review.Removed, withdraw.Error.Code);
    }

    [Fact]
    public async Task Withdraw_FreesTheSlot()
    {
        var customer = _world.Account(AccountKind.Individual);
        var product = _world.Product(_world.Store());
        await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "products", product, 3, null), CancellationToken.None);

        var withdrawn = await new WithdrawMyReviewHandler(_world.Reviews, _world.Summaries, _world.UnitOfWork)
            .HandleAsync(new WithdrawMyReviewCommand(customer, "product", product), CancellationToken.None);
        var again = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "product", product, 5, null), CancellationToken.None);

        Assert.True(withdrawn.IsSuccess);
        Assert.True(again.IsSuccess);
        Assert.Equal((1, 5), _world.Summaries.Get(ReviewTarget.Product, product));
    }

    [Fact]
    public void ErrorCatalog_MatchesTheCodes()
    {
        var catalog = ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));
        var inCode = typeof(ReviewsErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        var inCatalog = catalog.All.Where(d => d.Module == "Reviews").Select(d => d.Code).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
    }

    [Fact]
    public async Task Bookables_AreReviewed_UnderTheirOwnKindOnly()
    {
        var customer = _world.Account(AccountKind.Individual);
        var store = _world.Store();
        var course = _world.Bookable(store, "course");
        var hidden = _world.Bookable(store, "activity", visible: false);

        var written = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "courses", course, 5, "great"), CancellationToken.None);
        var wrongKind = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "activities", course, 5, null), CancellationToken.None);
        var notShown = await _world.Write().HandleAsync(new WriteMyReviewCommand(customer, "activities", hidden, 5, null), CancellationToken.None);

        Assert.True(written.IsSuccess);
        Assert.Equal((1, 5), _world.Summaries.Get(ReviewTarget.Bookable, course));
        Assert.Equal(ReviewsErrorCodes.Target.NotFound, wrongKind.Error.Code);
        Assert.Equal(ReviewsErrorCodes.Target.NotFound, notShown.Error.Code);
    }

    private sealed class World : IAccountDirectory, IStoreDirectory, IProductDirectory, IBookableDirectory, IReviewRepository, IReviewsUnitOfWork
    {
        private readonly Dictionary<Guid, AccountInfo> _accounts = [];
        private readonly Dictionary<Guid, StoreInfo> _stores = [];
        private readonly Dictionary<Guid, ProductInfo> _products = [];
        private readonly Dictionary<Guid, BookableInfo> _bookables = [];
        private readonly List<Review> _reviews = [];

        public FakeSummaries Summaries { get; } = new();

        public IClock Clock { get; } = new FixedClock();

        public IReviewRepository Reviews => this;

        public IReviewsUnitOfWork UnitOfWork => this;

        public WriteMyReviewHandler Write() => new(this, this, this, this, this, Summaries, this, Clock);

        public Guid Account(AccountKind kind, AccountState state = AccountState.Active)
        {
            var id = Guid.NewGuid();
            _accounts[id] = new AccountInfo(id, kind, state, true, "Ahmed", "ar");
            return id;
        }

        public Guid Store(bool active = true)
        {
            var id = Guid.NewGuid();
            _stores[id] = new StoreInfo(id, "SS-100001", null, active ? StoreState.Active : StoreState.Closed, active, "EGP", false, Guid.NewGuid());
            return id;
        }

        public Guid Product(Guid storeId, bool visible = true)
        {
            var id = Guid.NewGuid();
            _products[id] = new ProductInfo(id, storeId, visible);
            return id;
        }

        public Guid Bookable(Guid storeId, string kind, bool visible = true)
        {
            var id = Guid.NewGuid();
            _bookables[id] = new BookableInfo(id, storeId, kind, visible);
            return id;
        }

        Task<BookableInfo?> IBookableDirectory.GetAsync(Guid bookableId, CancellationToken cancellationToken) => Task.FromResult(_bookables.GetValueOrDefault(bookableId));

        public Task<AccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(_accounts.GetValueOrDefault(userId));

        public Task<StoreInfo?> GetAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(_stores.GetValueOrDefault(storeId));

        public Task<StoreInfo?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(_stores.Values.FirstOrDefault(s => s.OwnerUserId == userId));

        public Task<IReadOnlyList<StoreInfo>> GetManyAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StoreInfo>>(_stores.Values.Where(s => storeIds.Contains(s.StoreId)).ToList());

        Task<ProductInfo?> IProductDirectory.GetAsync(Guid productId, CancellationToken cancellationToken) => Task.FromResult(_products.GetValueOrDefault(productId));

        public Task<Review?> GetByIdAsync(ReviewId id, CancellationToken cancellationToken = default) => Task.FromResult(_reviews.FirstOrDefault(r => r.Id == id));

        public void Add(Review aggregate) => _reviews.Add(aggregate);

        public void Remove(Review aggregate) => _reviews.Remove(aggregate);

        public Task<Review?> FindAsync(ReviewTarget target, Guid targetId, Guid customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_reviews.FirstOrDefault(r => r.Target == target && r.TargetId == targetId && r.CustomerId == customerId));

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, TransactionOptions? options = null, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
        {
        }

        public Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
            where TEntity : class => Task.CompletedTask;

        public Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }

    internal sealed class FakeSummaries : IRatingSummaries
    {
        private readonly Dictionary<(ReviewTarget, Guid), (int Count, int Sum)> _items = [];

        public (int Count, int Sum) Get(ReviewTarget target, Guid id) => _items.GetValueOrDefault((target, id));

        public Task ApplyAsync(ReviewTarget target, Guid targetId, int countDelta, int sumDelta, CancellationToken cancellationToken = default)
        {
            var (count, sum) = Get(target, targetId);
            _items[(target, targetId)] = (count + countDelta, sum + sumDelta);
            return Task.CompletedTask;
        }

        public Task<RatingSummary> GetAsync(ReviewTarget target, Guid targetId, CancellationToken cancellationToken = default)
        {
            var (count, sum) = Get(target, targetId);
            return Task.FromResult(new RatingSummary(count, sum));
        }
    }
}
