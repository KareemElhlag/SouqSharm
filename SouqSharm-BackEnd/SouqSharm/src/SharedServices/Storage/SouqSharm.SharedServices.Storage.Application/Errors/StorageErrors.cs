using System.Globalization;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedServices.Storage.Application.Errors;

public static class StorageErrors
{
    public static readonly Error FileRequired = new Error(StorageErrorCodes.Upload.FileRequired).ForField("file");
    public static readonly Error PurposeInvalid = new Error(StorageErrorCodes.Upload.PurposeInvalid).ForField("purpose");
    public static readonly Error NotFound = new(StorageErrorCodes.File.NotFound);
    public static readonly Error NotOwner = new(StorageErrorCodes.File.NotOwner);
    public static readonly Error PurposeMismatch = new(StorageErrorCodes.File.PurposeMismatch);
    public static readonly Error InUse = new(StorageErrorCodes.File.InUse);
    public static readonly Error LinkInvalid = new(StorageErrorCodes.Link.Invalid);
    public static readonly Error Unavailable = new(StorageErrorCodes.Storage.Unavailable);

    public static Error TooLarge(long maxBytes) =>
        new Error(StorageErrorCodes.Upload.TooLarge, ("max", (maxBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture))).ForField("file");

    public static Error TypeNotAllowed(IEnumerable<string> allowed) =>
        new Error(StorageErrorCodes.Upload.TypeNotAllowed, ("allowed", string.Join(", ", allowed))).ForField("file");
}
