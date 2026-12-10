using FluentValidation;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application.Errors;
using SouqSharm.SharedServices.Storage.Application.Uploads;

namespace SouqSharm.SharedServices.Storage.Application.Validation;

// Request shape only: a known purpose and a present file. Size and real image type are read from the
// stream by the handler (a declared length can lie), so they are not duplicated here.

public sealed class UploadFileCommandValidator : AbstractValidator<UploadFileCommand>
{
    public UploadFileCommandValidator()
    {
        RuleFor(x => x.Purpose).Must(StoragePurposes.IsKnown).WithErrorCode(StorageErrorCodes.Upload.PurposeInvalid);
        RuleFor(x => x.Content).NotNull().WithErrorCode(StorageErrorCodes.Upload.FileRequired);
    }
}
