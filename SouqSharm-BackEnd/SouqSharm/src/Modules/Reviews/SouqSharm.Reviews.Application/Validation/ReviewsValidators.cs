using FluentValidation;
using SouqSharm.Reviews.Application.Reviews;
using SouqSharm.Reviews.Domain.Errors;
using SouqSharm.Reviews.Domain.Reviews;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.Reviews.Application.Validation;

// Request shape only, mirroring what the handlers/domain already refuse, with the same catalog codes.
// Target existence/visibility and author rules stay in the handlers.

public sealed class WriteMyReviewCommandValidator : AbstractValidator<WriteMyReviewCommand>
{
    public WriteMyReviewCommandValidator()
    {
        RuleFor(x => x.Target).Must(ReviewInputRules.IsValidTarget).WithErrorCode(ReviewsErrorCodes.Target.Invalid);
        RuleFor(x => x.Rating).InclusiveBetween(1, 5).WithErrorCode(ReviewsErrorCodes.Review.RatingInvalid);
        RuleFor(x => x.Comment).MaximumLength(Review.MaxCommentLength).WithErrorCode(ReviewsErrorCodes.Review.CommentTooLong);
    }
}

public sealed class WithdrawMyReviewCommandValidator : AbstractValidator<WithdrawMyReviewCommand>
{
    public WithdrawMyReviewCommandValidator() =>
        RuleFor(x => x.Target).Must(ReviewInputRules.IsValidTarget).WithErrorCode(ReviewsErrorCodes.Target.Invalid);
}

public sealed class RemoveReviewCommandValidator : AbstractValidator<RemoveReviewCommand>
{
    public RemoveReviewCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(ReviewsErrorCodes.Review.ReasonRequired).Length(1, Review.MaxReasonLength).WithErrorCode(ReviewsErrorCodes.Review.ReasonRequired);
}

public sealed class ListReviewsQueryValidator : AbstractValidator<ListReviewsQuery>
{
    public ListReviewsQueryValidator() =>
        RuleFor(x => x.Target).Must(ReviewInputRules.IsValidTarget).WithErrorCode(ReviewsErrorCodes.Target.Invalid);
}

public sealed class ListAllReviewsQueryValidator : AbstractValidator<ListAllReviewsQuery>
{
    public ListAllReviewsQueryValidator() =>
        RuleFor(x => x.Target)
            .Must(target => string.IsNullOrWhiteSpace(target) || ReviewInputRules.IsValidTarget(target))
            .WithErrorCode(SharedKernelErrorCodes.Validation.Invalid);
}

internal static class ReviewInputRules
{
    /// <summary>The route names the handlers accept (singular or plural).</summary>
    public static bool IsValidTarget(string? target) => target?.Trim().ToUpperInvariant() is
        "STORE" or "STORES" or "PRODUCT" or "PRODUCTS"
        or "ACTIVITY" or "ACTIVITIES" or "COURSE" or "COURSES" or "SERVICE" or "SERVICES";
}
