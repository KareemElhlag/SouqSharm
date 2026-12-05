using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreProfileApprovalTests
{
    [Fact]
    public void Approve_PublishesTheCompletedProfile()
    {
        var store = TestData.Draft();
        var revision = store.PendingProfileEdit!;
        var final = TestData.FullProfile();

        Assert.True(store.ApproveProfileEdit(revision.Id, final, LanguageCode.Defaults, TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(final, store.Profile);
        Assert.Null(store.PendingProfileEdit);
        Assert.Equal(ApprovalState.Approved, revision.Approval.State);
        Assert.Equal(final, revision.Proposed);
        Assert.IsType<StoreProfileEditApproved>(store.DomainEvents.Last());
    }

    [Fact]
    public void Approve_NeedsEveryLanguage()
    {
        var store = TestData.Draft();
        var arabicOnly = TestData.ArabicProfile();

        var error = store.ApproveProfileEdit(store.PendingProfileEdit!.Id, arabicOnly, LanguageCode.Defaults, TestData.Staff, TestData.Now).Error;

        Assert.Equal(StoresErrorCodes.Profile.TranslationMissing, error.Code);
        Assert.NotNull(store.PendingProfileEdit);
        Assert.Null(store.Profile);
    }

    [Fact]
    public void Approve_ChecksTheDescriptionLanguagesToo()
    {
        var store = TestData.Draft();
        var final = StoreProfile.Create(LanguageCode.Arabic, TestData.AllLanguages("n"), TestData.Text("وصف")).Value;

        Assert.Equal(StoresErrorCodes.Profile.TranslationMissing, store.ApproveProfileEdit(store.PendingProfileEdit!.Id, final, LanguageCode.Defaults, TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void Approve_AStaleRevisionId_IsRefused()
    {
        var store = TestData.Draft();

        Assert.Equal(StoresErrorCodes.Profile.StaleRevision, store.ApproveProfileEdit(Guid.NewGuid(), TestData.FullProfile(), LanguageCode.Defaults, TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void Approve_OrReject_WithNothingPending_IsRefused()
    {
        var store = TestData.Active();

        Assert.Equal(StoresErrorCodes.Profile.NoPendingEdit, store.ApproveProfileEdit(Guid.NewGuid(), TestData.FullProfile(), LanguageCode.Defaults, TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoresErrorCodes.Profile.NoPendingEdit, store.RejectProfileEdit(Guid.NewGuid(), "x", TestData.Staff, TestData.Now).Error.Code);
    }

    [Fact]
    public void Submit_KeepsTheApprovedProfileVisible_AndAllowsOnlyOnePending()
    {
        var store = TestData.Active();
        var approved = store.Profile;

        var submitted = store.SubmitProfileEdit(TestData.ArabicProfile("اسم جديد"), TestData.Merchant, TestData.Now);

        Assert.True(submitted.IsSuccess);
        Assert.Equal(approved, store.Profile);
        Assert.Equal(submitted.Value, store.PendingProfileEdit!.Id);
        Assert.Equal(StoresErrorCodes.Profile.EditPending, store.SubmitProfileEdit(TestData.ArabicProfile("تاني"), TestData.Merchant, TestData.Now).Error.Code);
    }

    [Fact]
    public void Reject_NeedsAReason_AndKeepsTheOldProfile()
    {
        var store = TestData.Active();
        var approved = store.Profile;
        var id = store.SubmitProfileEdit(TestData.ArabicProfile("سيء"), TestData.Merchant, TestData.Now).Value;
        store.ClearDomainEvents();

        Assert.Equal(SharedKernelErrorCodes.Approval.ReasonRequired, store.RejectProfileEdit(id, " ", TestData.Staff, TestData.Now).Error.Code);
        Assert.True(store.RejectProfileEdit(id, "offensive name", TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(approved, store.Profile);
        Assert.Null(store.PendingProfileEdit);
        Assert.Equal(ApprovalState.Rejected, store.ProfileRevisions[^1].Approval.State);
        Assert.Equal("offensive name", Assert.IsType<StoreProfileEditRejected>(Assert.Single(store.DomainEvents)).Reason);
        Assert.True(store.SubmitProfileEdit(TestData.ArabicProfile("أحسن"), TestData.Merchant, TestData.Now).IsSuccess);
    }

    [Fact]
    public void Approval_CannotDropTheMerchantsDescription()
    {
        var store = Store.Create(TestData.Number(), TestData.Restaurants(), Currency.EGP,
            StoreProfile.Create(LanguageCode.Arabic, TestData.Text("مطعم"), TestData.Text("أكل بحري")).Value, TestData.Staff, TestData.Now).Value;
        var withoutDescription = StoreProfile.Create(LanguageCode.Arabic, TestData.AllLanguages("Sea"), description: null).Value;

        var dropped = store.ApproveProfileEdit(store.PendingProfileEdit!.Id, withoutDescription, LanguageCode.Defaults, TestData.Staff, TestData.Now);
        var kept = store.ApproveProfileEdit(store.PendingProfileEdit!.Id, TestData.FullProfile(), LanguageCode.Defaults, TestData.Staff, TestData.Now);

        Assert.Equal(StoresErrorCodes.Profile.TranslationMissing, dropped.Error.Code);
        Assert.True(kept.IsSuccess);
    }
}
