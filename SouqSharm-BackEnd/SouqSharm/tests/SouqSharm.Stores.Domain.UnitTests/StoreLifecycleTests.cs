using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreLifecycleTests
{
    [Fact]
    public void Create_StartsAsDraft_WithCategoryDefaults_AndAPendingProfile()
    {
        var category = TestData.Restaurants();
        var store = TestData.Draft(category);

        Assert.Equal(StoreStatus.Draft, store.Status);
        Assert.Equal(category.Id, store.CategoryId);
        Assert.Equal(category.DefaultCapabilities, store.Capabilities);
        Assert.Equal("SS-100001", store.Number.Value);
        Assert.Null(store.Profile);
        Assert.NotNull(store.PendingProfileEdit);
        Assert.Null(store.Owner);
        Assert.Empty(store.StatusHistory);
        Assert.Collection(store.DomainEvents,
            e => Assert.IsType<StoreCreated>(e),
            e => Assert.IsType<StoreProfileEditSubmitted>(e));
    }

    [Fact]
    public void Activate_NeedsAnApprovedProfile()
    {
        var store = TestData.Draft();
        store.LinkOwner(TestData.Merchant, TestData.Staff, TestData.Now);

        Assert.Equal(StoresErrorCodes.Activation.ProfileNotApproved, store.Activate(TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoreStatus.Draft, store.Status);
    }

    [Fact]
    public void Activate_NeedsAnOwner()
    {
        var store = TestData.Draft();
        store.ApproveProfileEdit(store.PendingProfileEdit!.Id, TestData.FullProfile(), LanguageCode.Defaults, TestData.Staff, TestData.Now);

        Assert.Equal(StoresErrorCodes.Activation.OwnerMissing, store.Activate(TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void Activate_WhenReady_LogsTheChange_AndRaisesAnEvent()
    {
        var store = TestData.Draft();
        store.ApproveProfileEdit(store.PendingProfileEdit!.Id, TestData.FullProfile(), LanguageCode.Defaults, TestData.Staff, TestData.Now);
        store.LinkOwner(TestData.Merchant, TestData.Staff, TestData.Now);
        store.ClearDomainEvents();

        Assert.True(store.Activate(TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(StoreStatus.Active, store.Status);
        var change = Assert.Single(store.StatusHistory);
        Assert.Equal((StoreStatus.Draft, StoreStatus.Active, TestData.Staff), (change.From, change.To, change.ActorId));
        Assert.IsType<StoreActivated>(Assert.Single(store.DomainEvents));
    }

    [Fact]
    public void Activate_TwiceIsAnInvalidTransition() =>
        Assert.Equal(StoresErrorCodes.Status.InvalidTransition, TestData.Active().Activate(TestData.Staff, TestData.Now).Error.Code);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Suspend_NeedsAReason(string? reason)
    {
        var store = TestData.Active();

        Assert.Equal(StoresErrorCodes.Status.ReasonRequired, store.Suspend(reason, TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoresErrorCodes.Status.ReasonRequired, store.Suspend(new string('x', Store.MaxReasonLength + 1), TestData.Staff, TestData.Now).Error.Code);
        Assert.True(store.IsActive);
    }

    [Fact]
    public void Suspend_OnlyFromActive()
    {
        var error = TestData.Draft().Suspend("spam", TestData.Staff, TestData.Now).Error;

        Assert.Equal(StoresErrorCodes.Status.InvalidTransition, error.Code);
    }

    [Fact]
    public void Suspend_ThenRestore_LogsBothWithReasons()
    {
        var store = TestData.Active();

        Assert.True(store.Suspend("  fake products ", TestData.Staff, TestData.Now).IsSuccess);
        Assert.False(store.CanPublish(StoreCapabilities.Products));
        Assert.True(store.Restore(null, TestData.Staff, TestData.Now.AddDays(1)).IsSuccess);

        Assert.Equal(StoreStatus.Active, store.Status);
        Assert.Collection(store.StatusHistory.Skip(1),
            c => Assert.Equal((StoreStatus.Suspended, "fake products"), (c.To, c.Reason)),
            c => Assert.Equal((StoreStatus.Suspended, StoreStatus.Active, (string?)null), (c.From, c.To, c.Reason)));
        Assert.Collection(store.DomainEvents,
            e => Assert.Equal("fake products", Assert.IsType<StoreSuspended>(e).Reason),
            e => Assert.IsType<StoreRestored>(e));
    }

    [Fact]
    public void Restore_OnlyFromSuspended_AndNeedsAnOwnerAgain()
    {
        var store = TestData.Active();
        Assert.Equal(StoresErrorCodes.Status.InvalidTransition, store.Restore(null, TestData.Staff, TestData.Now).Error.Code);

        store.Suspend("owner left", TestData.Staff, TestData.Now);
        Assert.True(store.UnlinkOwner(TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(StoresErrorCodes.Activation.OwnerMissing, store.Restore("back", TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoreStatus.Suspended, store.Status);
    }

    [Fact]
    public void Close_WorksFromAnyOpenState_AndIsFinal()
    {
        var draft = TestData.Draft();
        var active = TestData.Active();
        var suspended = TestData.Active();
        suspended.Suspend("x", TestData.Staff, TestData.Now);

        foreach (var store in new[] { draft, active, suspended })
        {
            Assert.Equal(StoresErrorCodes.Status.ReasonRequired, store.Close(" ", TestData.Staff, TestData.Now).Error.Code);
            Assert.True(store.Close("merchant asked", TestData.Staff, TestData.Now).IsSuccess);
            Assert.Equal(StoreStatus.Closed, store.Status);
            Assert.Equal("merchant asked", store.StatusHistory[^1].Reason);
        }

        Assert.Equal(StoresErrorCodes.Store.Closed, active.Close("again", TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoresErrorCodes.Store.Closed, active.Restore(null, TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoresErrorCodes.Store.Closed, draft.Activate(TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoresErrorCodes.Store.Closed, active.Suspend("x", TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void Closed_RefusesEveryChange()
    {
        var store = TestData.Active();
        store.Close("done", TestData.Staff, TestData.Now);
        var now = TestData.Now;

        Assert.All(new[]
        {
            store.LinkOwner(Guid.NewGuid(), TestData.Staff, now),
            store.UnlinkOwner(TestData.Staff, now),
            store.TransferOwner(Guid.NewGuid(), TestData.Staff, now),
            store.ChangeCapabilities(StoreCapabilities.Services, TestData.Staff, now),
            store.ChangeCategory(TestData.Hospitals(), TestData.Staff, now),
            store.SetLocation(null),
            store.SetAllows360Media(true),
            store.ChangeCurrency(Currency.USD, false, TestData.Staff, now),
        }, r => Assert.Equal(StoresErrorCodes.Store.Closed, r.Error.Code));
        Assert.Equal(StoresErrorCodes.Store.Closed, store.SubmitProfileEdit(TestData.ArabicProfile(), TestData.Merchant, now).Error.Code);
    }

    [Fact]
    public void CanPublish_NeedsActive_AndTheCapability()
    {
        var store = TestData.Active();

        Assert.True(store.CanPublish(StoreCapabilities.Restaurants));
        Assert.False(store.CanPublish(StoreCapabilities.Hotels));
        Assert.False(store.CanPublish(StoreCapabilities.None));
        Assert.False(TestData.Draft().CanPublish(StoreCapabilities.Products));
    }
}
