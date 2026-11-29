using Microsoft.AspNetCore.Mvc;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Controllers;

/// <summary>
/// Base class for every module controller. A failed <see cref="Result"/> always becomes the unified error response
/// (code, localized message, traceId); success shapes stay with each action.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>The unified error response for <paramref name="error"/> (status from the error catalog).</summary>
    [NonAction]
    public static IActionResult Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ErrorActionResult(error);
    }

    /// <summary>204 on success, otherwise the error response.</summary>
    [NonAction]
    public IActionResult FromResult(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    /// <summary><paramref name="onSuccess"/> on success, otherwise the error response.</summary>
    [NonAction]
    public static IActionResult FromResult<TValue>(Result<TValue> result, Func<TValue, IActionResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        return result.IsSuccess ? onSuccess(result.Value) : Failure(result.Error);
    }
}
