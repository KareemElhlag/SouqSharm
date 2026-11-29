using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Controllers;

/// <summary>Writes an <see cref="Error"/> through <see cref="ErrorResponseFactory"/> (same body as every other error).</summary>
public sealed class ErrorActionResult(Error error) : IActionResult
{
    public Error Error { get; } = error;

    public Task ExecuteResultAsync(ActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.HttpContext.RequestServices.GetRequiredService<ErrorResponseFactory>().WriteAsync(context.HttpContext, Error);
    }
}
