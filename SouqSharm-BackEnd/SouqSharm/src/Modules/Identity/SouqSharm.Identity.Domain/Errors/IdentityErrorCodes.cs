namespace SouqSharm.Identity.Domain.Errors;

/// <summary>The only place in code where Identity error keys are written (catalog: Identity.errors.json).</summary>
public static class IdentityErrorCodes
{
    public static class Email
    {
        public const string Invalid = "ID.Email.Invalid";
    }

    public static class Phone
    {
        public const string Invalid = "ID.Phone.Invalid";
    }

    public static class Name
    {
        public const string Invalid = "ID.Name.Invalid";
    }

    public static class StoreNumber
    {
        public const string Invalid = "ID.StoreNumber.Invalid";
    }

    public static class Activity
    {
        public const string InvalidCode = "ID.Activity.InvalidCode";
    }

    public static class User
    {
        public const string InvalidCredentials = "ID.User.InvalidCredentials";
        public const string LockedOut = "ID.User.LockedOut";
        public const string Suspended = "ID.User.Suspended";
        public const string Closed = "ID.User.Closed";
        public const string EmailTaken = "ID.User.EmailTaken";
        public const string PhoneTaken = "ID.User.PhoneTaken";
        public const string InvalidTransition = "ID.User.InvalidTransition";
    }

    public static class Address
    {
        public const string Invalid = "ID.Address.Invalid";
        public const string LimitReached = "ID.Address.LimitReached";
        public const string NotFound = "ID.Address.NotFound";
    }

    public static class JobSeeker
    {
        public const string AlreadyExists = "ID.JobSeeker.AlreadyExists";
        public const string NotFound = "ID.JobSeeker.NotFound";
        public const string HeadlineRequired = "ID.JobSeeker.HeadlineRequired";
        public const string InvalidExperience = "ID.JobSeeker.InvalidExperience";
        public const string TooManySkills = "ID.JobSeeker.TooManySkills";
    }

    public static class Store
    {
        public const string OwnerNameInvalid = "ID.Store.OwnerNameInvalid";
        public const string InvalidTransition = "ID.Store.InvalidTransition";
        public const string NotEditable = "ID.Store.NotEditable";
        public const string NotActive = "ID.Store.NotActive";
        public const string ActivityAlreadyAdded = "ID.Store.ActivityAlreadyAdded";
        public const string TooManyActivities = "ID.Store.TooManyActivities";
        public const string ActivityNotFound = "ID.Store.ActivityNotFound";
        public const string NoCompletedActivity = "ID.Store.NoCompletedActivity";
        public const string ActivityProfileIncomplete = "ID.Store.ActivityProfileIncomplete";
        public const string ActivityInvalidTransition = "ID.Store.ActivityInvalidTransition";
        public const string RejectionReasonRequired = "ID.Store.RejectionReasonRequired";
    }
}
