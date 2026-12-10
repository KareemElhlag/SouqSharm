using FluentValidation.Results;
using SouqSharm.SharedServices.Storage.Application.Errors;
using SouqSharm.SharedServices.Storage.Application.Uploads;
using SouqSharm.SharedServices.Storage.Application.Validation;

namespace SouqSharm.SharedServices.Storage.Tests;

public sealed class StorageValidatorTests
{
    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    [Fact]
    public void Upload_RequiresAKnownPurposeAndAFile()
    {
        var validator = new UploadFileCommandValidator();
        var invalid = validator.Validate(new UploadFileCommand(Guid.NewGuid(), "avatars", "photo.png", null));
        Assert.Contains(StorageErrorCodes.Upload.PurposeInvalid, Codes(invalid));
        Assert.Contains(StorageErrorCodes.Upload.FileRequired, Codes(invalid));
        using var content = new MemoryStream([1, 2, 3]);
        Assert.True(validator.Validate(new UploadFileCommand(Guid.NewGuid(), "store-media", "photo.png", content)).IsValid);
    }
}
