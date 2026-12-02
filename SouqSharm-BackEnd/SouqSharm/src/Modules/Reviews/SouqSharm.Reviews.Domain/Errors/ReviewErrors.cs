using System.Globalization;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Reviews.Domain.Errors;

public static class ReviewErrors
{
    public static readonly Error NotFound = new(ReviewsErrorCodes.Review.NotFound);
    public static readonly Error RatingInvalid = new(ReviewsErrorCodes.Review.RatingInvalid);
    public static readonly Error Removed = new(ReviewsErrorCodes.Review.Removed);
    public static readonly Error AlreadyRemoved = new(ReviewsErrorCodes.Review.AlreadyRemoved);
    public static readonly Error TargetInvalid = new(ReviewsErrorCodes.Target.Invalid);
    public static readonly Error TargetNotFound = new(ReviewsErrorCodes.Target.NotFound);
    public static readonly Error NotCustomer = new(ReviewsErrorCodes.Author.NotCustomer);
    public static readonly Error AuthorInactive = new(ReviewsErrorCodes.Author.Inactive);
    public static readonly Error OwnStore = new(ReviewsErrorCodes.Author.OwnStore);

    public static Error CommentTooLong(int max) => new(ReviewsErrorCodes.Review.CommentTooLong, ("max", max.ToString(CultureInfo.InvariantCulture)));

    public static Error ReasonRequired(int max) => new(ReviewsErrorCodes.Review.ReasonRequired, ("max", max.ToString(CultureInfo.InvariantCulture)));
}
