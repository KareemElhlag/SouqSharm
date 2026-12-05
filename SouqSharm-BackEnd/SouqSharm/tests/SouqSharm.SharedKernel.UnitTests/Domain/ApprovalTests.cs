using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class ApprovalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reviewer = Guid.NewGuid();

    [Fact]
    public void Submit_IsPending_WithoutAReview()
    {
        var approval = Approval.Submit(Now);

        Assert.Equal(ApprovalState.Pending, approval.State);
        Assert.True(approval.IsPending);
        Assert.Null(approval.LastReview);
        Assert.Equal(Now, approval.SubmittedAtUtc);
    }

    [Fact]
    public void Approve_RecordsWhoAndWhen()
    {
        var approved = Approval.Submit(Now).Approve(Reviewer, Now.AddHours(1)).Value;

        Assert.True(approved.IsApproved);
        Assert.Equal(ApprovalState.Approved, approved.LastReview!.Decision);
        Assert.Equal(Reviewer, approved.LastReview.ReviewerId);
        Assert.Equal(Now.AddHours(1), approved.LastReview.AtUtc);
        Assert.Null(approved.LastReview.Reason);
    }

    [Fact]
    public void Reject_NeedsAReason_AndKeepsIt()
    {
        var pending = Approval.Submit(Now);

        Assert.Equal(SharedKernelErrorCodes.Approval.ReasonRequired, pending.Reject(Reviewer, "  ", Now).Error.Code);
        Assert.Equal(SharedKernelErrorCodes.Approval.ReasonRequired, pending.Reject(Reviewer, new string('x', 1001), Now).Error.Code);

        var rejected = pending.Reject(Reviewer, " blurry logo ", Now).Value;
        Assert.Equal(ApprovalState.Rejected, rejected.State);
        Assert.Equal("blurry logo", rejected.LastReview!.Reason);
    }

    [Fact]
    public void OnlyPending_CanBeDecided()
    {
        var approved = Approval.Submit(Now).Approve(Reviewer, Now).Value;
        var rejected = Approval.Submit(Now).Reject(Reviewer, "no", Now).Value;

        Assert.Equal(SharedKernelErrorCodes.Approval.NotPending, approved.Approve(Reviewer, Now).Error.Code);
        Assert.Equal(SharedKernelErrorCodes.Approval.NotPending, approved.Reject(Reviewer, "late", Now).Error.Code);
        Assert.Equal(SharedKernelErrorCodes.Approval.NotPending, rejected.Approve(Reviewer, Now).Error.Code);
    }

    [Fact]
    public void Decisions_DoNotChangeTheOriginal()
    {
        var pending = Approval.Submit(Now);
        _ = pending.Approve(Reviewer, Now);

        Assert.True(pending.IsPending);
    }
}
