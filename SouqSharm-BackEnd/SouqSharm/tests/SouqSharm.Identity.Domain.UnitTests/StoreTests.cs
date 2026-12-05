using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Stores.Events;
using SouqSharm.Identity.Domain.Users;

namespace SouqSharm.Identity.Domain.UnitTests;

public sealed class StoreTests
{
    private static readonly Guid Admin = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Register_CreatesDraftStore_WithFirstActivityInDraft()
    {
        var store = TestData.NewStore("hotel");

        Assert.Equal(AccountType.Store, store.AccountType);
        Assert.Equal(StoreVerificationStatus.Draft, store.VerificationStatus);
        Assert.Equal("SS-104382", store.StoreNumber.Value);
        var activity = Assert.Single(store.Activities);
        Assert.Equal("hotel", activity.Code.Value);
        Assert.Equal(ActivityStatus.Draft, activity.Status);
        Assert.Contains(store.DomainEvents, e => e is StoreRegistered);
    }

    [Fact]
    public void Register_RequiresOwnerName()
    {
        var result = Store.Register(
            TestData.NewStore().Email, TestData.NewStore().PhoneNumber, "hash", SharedKernel.Primitives.LanguageCode.English,
            ValueObjects.StoreNumber.FromSequence(1), TestData.NewStore().StoreName, "  ", TestData.Activity("retail"), TestData.Now);

        Assert.Equal(IdentityErrorCodes.Store.OwnerNameInvalid, result.Error.Code);
    }

    [Fact]
    public void Submit_RequiresACompletedActivityProfile()
    {
        var store = TestData.NewStore();

        Assert.Equal(IdentityErrorCodes.Store.NoCompletedActivity, store.SubmitForVerification(TestData.Now).Error.Code);
    }

    [Fact]
    public void FullLifecycle_Draft_Pending_Active_CanOperate()
    {
        var store = TestData.NewStore();
        var retail = TestData.Activity("retail");

        Assert.False(store.CanOperate(retail));
        Assert.True(store.MarkActivityProfileCompleted(retail).IsSuccess);
        Assert.True(store.SubmitForVerification(TestData.Now).IsSuccess);
        Assert.Equal(ActivityStatus.PendingApproval, Assert.Single(store.Activities).Status);

        Assert.True(store.Approve(Admin, TestData.Now).IsSuccess);

        Assert.Equal(StoreVerificationStatus.Active, store.VerificationStatus);
        Assert.Equal(Admin, store.VerifiedBy);
        Assert.True(store.CanOperate(retail));
        Assert.Contains(store.DomainEvents, e => e is StoreApproved);
    }

    [Fact]
    public void Reject_RequiresReason_ThenStoreCanResubmit()
    {
        var store = TestData.NewStore();
        store.MarkActivityProfileCompleted(TestData.Activity("retail"));
        store.SubmitForVerification(TestData.Now);

        Assert.Equal(IdentityErrorCodes.Store.RejectionReasonRequired, store.Reject(" ", TestData.Now).Error.Code);
        Assert.True(store.Reject("Missing commercial registration", TestData.Now).IsSuccess);
        Assert.Equal(StoreVerificationStatus.Rejected, store.VerificationStatus);
        Assert.Equal(ActivityStatus.Draft, Assert.Single(store.Activities).Status);

        Assert.True(store.SubmitForVerification(TestData.Now).IsSuccess);
        Assert.Null(store.RejectionReason);
    }

    [Fact]
    public void InvalidTransitions_AreRejected_WithFromAndTo()
    {
        var store = TestData.NewStore();

        var error = store.Approve(Admin, TestData.Now).Error;

        Assert.Equal(IdentityErrorCodes.Store.InvalidTransition, error.Code);
        Assert.Equal("Draft", error.Parameters["from"]);
        Assert.Equal("Active", error.Parameters["to"]);
    }

    [Fact]
    public void ActiveStore_AddsMoreActivities_WithOrWithoutApproval()
    {
        var store = ActiveStore();
        var restaurant = TestData.Activity("restaurant");
        var tours = TestData.Activity("tours");

        Assert.True(store.AddActivity(restaurant, TestData.Now).IsSuccess);
        Assert.True(store.AddActivity(tours, TestData.Now).IsSuccess);
        Assert.Equal(IdentityErrorCodes.Store.ActivityAlreadyAdded, store.AddActivity(tours, TestData.Now).Error.Code);

        Assert.Equal(IdentityErrorCodes.Store.ActivityProfileIncomplete, store.SubmitActivity(restaurant, true, TestData.Now).Error.Code);

        store.MarkActivityProfileCompleted(restaurant);
        store.MarkActivityProfileCompleted(tours);
        store.SubmitActivity(restaurant, requiresApproval: false, TestData.Now);
        store.SubmitActivity(tours, requiresApproval: true, TestData.Now);

        Assert.True(store.CanOperate(restaurant));
        Assert.False(store.CanOperate(tours));

        Assert.True(store.ApproveActivity(tours, TestData.Now).IsSuccess);
        Assert.True(store.CanOperate(tours));
    }

    [Fact]
    public void Activities_AreLimited()
    {
        var store = TestData.NewStore();
        for (var i = 1; i < Store.MaxActivities; i++)
        {
            store.AddActivity(TestData.Activity($"activity-{i}"), TestData.Now);
        }

        Assert.Equal(IdentityErrorCodes.Store.TooManyActivities, store.AddActivity(TestData.Activity("one-more"), TestData.Now).Error.Code);
    }

    [Fact]
    public void SuspendedStore_CannotOperateOrBeEdited_UntilReinstated()
    {
        var store = ActiveStore();
        var retail = TestData.Activity("retail");

        Assert.True(store.SuspendStore("Complaints", TestData.Now).IsSuccess);
        Assert.False(store.CanOperate(retail));
        Assert.Equal(IdentityErrorCodes.Store.NotEditable, store.AddActivity(TestData.Activity("tours"), TestData.Now).Error.Code);

        Assert.True(store.ReinstateStore(TestData.Now).IsSuccess);
        Assert.True(store.CanOperate(retail));
    }

    [Fact]
    public void SuspendedUserAccount_StopsTheStoreFromOperating()
    {
        var store = ActiveStore();

        store.Suspend("closed by owner", TestData.Staff, TestData.Now);

        Assert.False(store.CanOperate(TestData.Activity("retail")));
    }

    private static Store ActiveStore()
    {
        var store = TestData.NewStore();
        store.MarkActivityProfileCompleted(TestData.Activity("retail"));
        store.SubmitForVerification(TestData.Now);
        store.Approve(Admin, TestData.Now);
        return store;
    }
}
