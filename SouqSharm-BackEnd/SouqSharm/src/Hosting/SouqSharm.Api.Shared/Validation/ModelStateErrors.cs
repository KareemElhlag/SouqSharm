using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Validation;

/// <summary>
/// Body that cannot be read (bad JSON, wrong type, missing body) → 400 GEN.Validation with VAL.Invalid per field,
/// in the same shape as FluentValidation errors. Required-field checks are left to FluentValidation only.
/// </summary>
internal static class ModelStateErrors
{
    public static IActionResult ToResponse(ActionContext context)
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .Select(entry =>
            {
                var field = ValidationFailureMapper.ToFieldPath(entry.Key.TrimStart('$', '.'));
                var error = new Error(SharedKernelErrorCodes.Validation.Invalid);
                return field.Length == 0 ? error : error.ForField(field);
            })
            .ToList();

        if (errors.Count == 0)
        {
            errors.Add(new Error(SharedKernelErrorCodes.Validation.Invalid));
        }

        return ApiControllerBase.Failure(new ValidationError(errors));
    }
}
