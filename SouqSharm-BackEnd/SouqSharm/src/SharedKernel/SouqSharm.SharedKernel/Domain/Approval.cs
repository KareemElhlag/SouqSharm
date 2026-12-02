using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Domain;

/// <summary>Where a piece of content is in the team's review (decision 7).</summary>
public enum ApprovalState
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
}

/// <summary>One decision of the team: who, when, and why (the reason is required for a rejection).</summary>
public sealed class ApprovalReview : ValueObject
{
    public const int MaxReasonLength = 1000;

    internal ApprovalReview(ApprovalState decision, Guid reviewerId, DateTimeOffset atUtc, string? reason)
    {
        Decision = decision;
        ReviewerId = reviewerId;
        AtUtc = atUtc;
        Reason = reason;
    }

    public ApprovalState Decision { get; }

    public Guid ReviewerId { get; }

    public DateTimeOffset AtUtc { get; }

    public string? Reason { get; }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Decision;
        yield return ReviewerId;
        yield return AtUtc;
        yield return Reason;
    }
}

/// <summary>
/// Reusable approval of anything the team must review (store profile edits, products, offers…). Immutable: every
/// decision returns a new value. Only a Pending item can be decided; editing approved content means a new
/// <see cref="Submit"/> (back to Pending) — the owner decides what stays visible meanwhile.
/// </summary>
public sealed class Approval : ValueObject
{
    /// <summary>Required by EF Core (complex type with a nested complex property).</summary>
    private Approval()
    {
    }

    private Approval(ApprovalState state, DateTimeOffset submittedAtUtc, ApprovalReview? lastReview)
    {
        State = state;
        SubmittedAtUtc = submittedAtUtc;
        LastReview = lastReview;
    }

    public ApprovalState State { get; }

    public DateTimeOffset SubmittedAtUtc { get; }

    /// <summary>The decision that produced the current state (null while Pending).</summary>
    public ApprovalReview? LastReview { get; }

    public bool IsPending => State == ApprovalState.Pending;

    public bool IsApproved => State == ApprovalState.Approved;

    public static Approval Submit(DateTimeOffset now) => new(ApprovalState.Pending, now, null);

    public Result<Approval> Approve(Guid reviewerId, DateTimeOffset now)
    {
        if (!IsPending)
        {
            return ApprovalErrors.NotPending(State);
        }

        return new Approval(ApprovalState.Approved, SubmittedAtUtc, new ApprovalReview(ApprovalState.Approved, reviewerId, now, null));
    }

    public Result<Approval> Reject(Guid reviewerId, string? reason, DateTimeOffset now)
    {
        if (!IsPending)
        {
            return ApprovalErrors.NotPending(State);
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > ApprovalReview.MaxReasonLength)
        {
            return ApprovalErrors.ReasonRequired;
        }

        return new Approval(ApprovalState.Rejected, SubmittedAtUtc, new ApprovalReview(ApprovalState.Rejected, reviewerId, now, trimmed));
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return State;
        yield return SubmittedAtUtc;
        yield return LastReview;
    }
}

public static class ApprovalErrors
{
    public static readonly Error ReasonRequired = new(SharedKernelErrorCodes.Approval.ReasonRequired, ("max", ApprovalReview.MaxReasonLength.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    public static Error NotPending(ApprovalState state) =>
        new(SharedKernelErrorCodes.Approval.NotPending, ("state", state.ToString()));
}
