using SouqSharm.Reviews.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Reviews.Domain.Reviews;

public readonly record struct ReviewId(Guid Value) : IStronglyTypedId<Guid>
{
    public static ReviewId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

public enum ReviewTarget
{
    Store = 1,
    Product = 2,

    /// <summary>An activity, a course or a service (Bookables module).</summary>
    Bookable = 3,
}

/// <summary>
/// A customer's rating (1–5) with an optional comment on a store or a product (decision 8). Public at once, no
/// approval; one per customer per target; the author may edit it or withdraw it; the team removes it with a reason,
/// and a removed review blocks a new one from the same customer on the same target (Q10). No purchase needed in v1.
/// </summary>
public sealed class Review : AggregateRoot<ReviewId>
{
    public const int MaxCommentLength = 2000;
    public const int MaxReasonLength = 500;

    private Review(ReviewId id, ReviewTarget target, Guid targetId, Guid storeId, Guid customerId, int rating, string? comment, DateTimeOffset now)
        : base(id)
    {
        Target = target;
        TargetId = targetId;
        StoreId = storeId;
        CustomerId = customerId;
        Rating = rating;
        Comment = comment;
        CreatedAtUtc = now;
    }

    /// <summary>Required by EF Core.</summary>
    private Review()
    {
    }

    public ReviewTarget Target { get; private set; }

    public Guid TargetId { get; private set; }

    /// <summary>The store concerned (the target itself, or the product's store): lets a merchant read its reviews.</summary>
    public Guid StoreId { get; private set; }

    public Guid CustomerId { get; private set; }

    public int Rating { get; private set; }

    public string? Comment { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? EditedAtUtc { get; private set; }

    public bool IsRemoved { get; private set; }

    public string? RemovedReason { get; private set; }

    public Guid? RemovedBy { get; private set; }

    public DateTimeOffset? RemovedAtUtc { get; private set; }

    /// <summary>Counts in the rating summary (not removed).</summary>
    public bool Counts => !IsRemoved;

    public static Result<Review> Write(ReviewTarget target, Guid targetId, Guid storeId, Guid customerId, int rating, string? comment, DateTimeOffset now)
    {
        if (!Enum.IsDefined(target))
        {
            return ReviewErrors.TargetInvalid;
        }

        var text = Check(rating, comment);
        if (text.IsFailure)
        {
            return text.Error;
        }

        var review = new Review(new ReviewId(Guid.CreateVersion7(now)), target, targetId, storeId, customerId, rating, text.Value, now);
        review.Raise(new ReviewWritten(review.Id, target, targetId, rating, now));
        return review;
    }

    /// <summary>The author changes the rating or the comment. Removed reviews stay removed.</summary>
    public Result Edit(int rating, string? comment, DateTimeOffset now)
    {
        if (IsRemoved)
        {
            return ReviewErrors.Removed;
        }

        var text = Check(rating, comment);
        if (text.IsFailure)
        {
            return text.Error;
        }

        var oldRating = Rating;
        Rating = rating;
        Comment = text.Value;
        EditedAtUtc = now;
        Raise(new ReviewEdited(Id, Target, TargetId, oldRating, rating, now));
        return Result.Success();
    }

    public Result Remove(string? reason, Guid actorId, DateTimeOffset now)
    {
        if (IsRemoved)
        {
            return ReviewErrors.AlreadyRemoved;
        }

        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxReasonLength)
        {
            return ReviewErrors.ReasonRequired(MaxReasonLength);
        }

        IsRemoved = true;
        RemovedReason = text;
        RemovedBy = actorId;
        RemovedAtUtc = now;
        Raise(new ReviewRemoved(Id, Target, TargetId, Rating, now));
        return Result.Success();
    }

    private static Result<string?> Check(int rating, string? comment)
    {
        if (rating is < 1 or > 5)
        {
            return ReviewErrors.RatingInvalid;
        }

        var text = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (text?.Length > MaxCommentLength)
        {
            return ReviewErrors.CommentTooLong(MaxCommentLength);
        }

        return Result.Success(text);
    }
}

public sealed record ReviewWritten(ReviewId ReviewId, ReviewTarget Target, Guid TargetId, int Rating, DateTimeOffset At) : DomainEvent(At);

public sealed record ReviewEdited(ReviewId ReviewId, ReviewTarget Target, Guid TargetId, int OldRating, int NewRating, DateTimeOffset At) : DomainEvent(At);

public sealed record ReviewRemoved(ReviewId ReviewId, ReviewTarget Target, Guid TargetId, int Rating, DateTimeOffset At) : DomainEvent(At);
