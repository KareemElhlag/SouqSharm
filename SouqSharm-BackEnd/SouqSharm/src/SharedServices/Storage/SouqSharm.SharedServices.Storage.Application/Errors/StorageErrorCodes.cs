namespace SouqSharm.SharedServices.Storage.Application.Errors;

/// <summary>The only place in code where these error keys are written (catalog: Storage.errors.json).</summary>
public static class StorageErrorCodes
{
    public static class Upload
    {
        public const string FileRequired = "STG.Upload.FileRequired";
        public const string TooLarge = "STG.Upload.TooLarge";
        public const string TypeNotAllowed = "STG.Upload.TypeNotAllowed";
        public const string PurposeInvalid = "STG.Upload.PurposeInvalid";
    }

    public static class File
    {
        public const string NotFound = "STG.File.NotFound";
        public const string NotOwner = "STG.File.NotOwner";
        public const string PurposeMismatch = "STG.File.PurposeMismatch";
        public const string InUse = "STG.File.InUse";
    }

    public static class Link
    {
        public const string Invalid = "STG.Link.Invalid";
    }

    public static class Storage
    {
        public const string Unavailable = "STG.Storage.Unavailable";
    }
}
