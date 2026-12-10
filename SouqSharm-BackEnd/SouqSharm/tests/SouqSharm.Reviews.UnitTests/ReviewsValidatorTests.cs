using FluentValidation.Results;
using SouqSharm.Reviews.Application.Reviews;
using SouqSharm.Reviews.Application.Validation;
using SouqSharm.Reviews.Domain.Errors;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.Reviews.UnitTests;

public sealed class ReviewsValidatorTests
{
    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    [Fact]
    public void WriteReview_ChecksTargetRatingAndComment()
    {
        var validator = new WriteMyReviewCommandValidator();
        var invalid = validator.Validate(new WriteMyReviewCommand(Guid.NewGuid(), "orders", Guid.NewGuid(), 6, new string('x', 2001)));
        Assert.Contains(ReviewsErrorCodes.Target.Invalid, Codes(invalid));
        Assert.Contains(ReviewsErrorCodes.Review.RatingInvalid, Codes(invalid));
        Assert.Contains(ReviewsErrorCodes.Review.CommentTooLong, Codes(invalid));
        Assert.True(validator.Validate(new WriteMyReviewCommand(Guid.NewGuid(), "products", Guid.NewGuid(), 5, "great")).IsValid);
    }

    [Fact]
    public void WithdrawListAndRemove_CheckTargetAndReason()
    {
        Assert.Contains(ReviewsErrorCodes.Target.Invalid,
            Codes(new WithdrawMyReviewCommandValidator().Validate(new WithdrawMyReviewCommand(Guid.NewGuid(), "orders", Guid.NewGuid()))));
        Assert.Contains(ReviewsErrorCodes.Target.Invalid,
            Codes(new ListReviewsQueryValidator().Validate(new ListReviewsQuery("orders", Guid.NewGuid()))));
        Assert.True(new ListReviewsQueryValidator().Validate(new ListReviewsQuery("store", Guid.NewGuid())).IsValid);
        Assert.Contains(ReviewsErrorCodes.Review.ReasonRequired,
            Codes(new RemoveReviewCommandValidator().Validate(new RemoveReviewCommand(Guid.NewGuid(), "", Guid.NewGuid()))));
        Assert.Contains(SharedKernelErrorCodes.Validation.Invalid,
            Codes(new ListAllReviewsQueryValidator().Validate(new ListAllReviewsQuery(null, "orders", null, null))));
        Assert.True(new ListAllReviewsQueryValidator().Validate(new ListAllReviewsQuery(null, null, null, null)).IsValid);
    }
}
