namespace SouqSharm.Reviews.Domain.Errors;

/// <summary>The only place in code where these error keys are written (catalog: Reviews.errors.json).</summary>
public static class ReviewsErrorCodes
{
    public static class Review
    {
        public const string NotFound = "REV.Review.NotFound";
        public const string RatingInvalid = "REV.Review.RatingInvalid";
        public const string CommentTooLong = "REV.Review.CommentTooLong";
        public const string Removed = "REV.Review.Removed";
        public const string AlreadyRemoved = "REV.Review.AlreadyRemoved";
        public const string ReasonRequired = "REV.Review.ReasonRequired";
    }

    public static class Target
    {
        public const string Invalid = "REV.Target.Invalid";
        public const string NotFound = "REV.Target.NotFound";
    }

    public static class Author
    {
        public const string NotCustomer = "REV.Author.NotCustomer";
        public const string Inactive = "REV.Author.Inactive";
        public const string OwnStore = "REV.Author.OwnStore";
    }
}
