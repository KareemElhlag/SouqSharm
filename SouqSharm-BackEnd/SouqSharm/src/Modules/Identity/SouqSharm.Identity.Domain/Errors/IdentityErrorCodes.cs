namespace SouqSharm.Identity.Domain.Errors;

/// <summary>The only place in code where Identity error keys are written (catalog: Identity.errors.json).</summary>
public static class IdentityErrorCodes
{
    public static class Email
    {
        public const string Invalid = "ID.Email.Invalid";
        public const string Disposable = "ID.Email.Disposable";
    }

    public static class Phone
    {
        public const string Invalid = "ID.Phone.Invalid";
    }

    public static class Name
    {
        public const string Invalid = "ID.Name.Invalid";
    }

    public static class Text
    {
        public const string InvalidCharacters = "ID.Text.InvalidCharacters";
    }

    public static class Password
    {
        public const string TooShort = "ID.Password.TooShort";
        public const string TooLong = "ID.Password.TooLong";
        public const string TooCommon = "ID.Password.TooCommon";
        public const string ContainsPersonalInfo = "ID.Password.ContainsPersonalInfo";
        public const string CurrentIncorrect = "ID.Password.CurrentIncorrect";
        public const string SameAsCurrent = "ID.Password.SameAsCurrent";
    }

    public static class Terms
    {
        public const string NotAccepted = "ID.Terms.NotAccepted";
        public const string Outdated = "ID.Terms.Outdated";
    }

    public static class Auth
    {
        public const string InvalidRefreshToken = "ID.Auth.InvalidRefreshToken";
        public const string RefreshTokenReused = "ID.Auth.RefreshTokenReused";
        public const string RefreshTokenAlreadyUsed = "ID.Auth.RefreshTokenAlreadyUsed";
        public const string SessionExpired = "ID.Auth.SessionExpired";
        public const string SessionNotFound = "ID.Auth.SessionNotFound";
        public const string CsrfTokenInvalid = "ID.Auth.CsrfTokenInvalid";
        public const string InvalidClientType = "ID.Auth.InvalidClientType";
    }

    public static class Otp
    {
        public const string Invalid = "ID.Otp.Invalid";
        public const string TooManyAttempts = "ID.Otp.TooManyAttempts";
        public const string TooSoon = "ID.Otp.TooSoon";
        public const string LimitReached = "ID.Otp.LimitReached";
        public const string AlreadyVerified = "ID.Otp.AlreadyVerified";
        public const string NoDestination = "ID.Otp.NoDestination";
    }

    public static class Registration
    {
        public const string CaptchaFailed = "ID.Registration.CaptchaFailed";
        public const string LanguageUnsupported = "ID.Registration.LanguageUnsupported";
        public const string ContactRequired = "ID.Registration.ContactRequired";
    }

    public static class Staff
    {
        public const string NotFound = "ID.Staff.NotFound";
        public const string UnknownPermission = "ID.Staff.UnknownPermission";
        public const string CannotTerminateSelf = "ID.Staff.CannotTerminateSelf";
        public const string LastAdmin = "ID.Staff.LastAdmin";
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
        public const string ReasonRequired = "ID.User.ReasonRequired";
        public const string NotFound = "ID.User.NotFound";
        public const string TypeInvalid = "ID.User.TypeInvalid";
        public const string StatusInvalid = "ID.User.StatusInvalid";
        public const string OwnsStore = "ID.User.OwnsStore";
        public const string HasOpenRequests = "ID.User.HasOpenRequests";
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

    public static class Profile
    {
        public const string CityInvalid = "ID.Profile.CityInvalid";
    }
}
