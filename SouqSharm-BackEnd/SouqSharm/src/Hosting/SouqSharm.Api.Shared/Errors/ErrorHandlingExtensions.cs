using Microsoft.AspNetCore.Diagnostics;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Errors;

/// <summary>Wires the error catalog, the global exception handler and status-code responses.</summary>
public static class ErrorHandlingExtensions
{
    /// <summary>
    /// Loads every *.errors.json from the app folder and validates it.
    /// An invalid catalog stops the app at startup (ErrorCatalogException lists every violation).
    /// </summary>
    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var sources = Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path)));

        services.AddSingleton<IErrorCatalog>(ErrorCatalog.FromJson(sources));
        services.AddSingleton<ErrorResponseFactory>();
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }

    /// <summary>Wraps everything registered after it; see PlatformPipelineExtensions for the order.</summary>
    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseExceptionHandler();
        app.UseStatusCodePages(WriteStatusCodeErrorAsync);
        return app;
    }

    /// <summary>401/403/404 produced by the framework (no body) get the unified response too.</summary>
    private static Task WriteStatusCodeErrorAsync(StatusCodeContext context)
    {
        var code = context.HttpContext.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => SharedKernelErrorCodes.General.Unauthorized,
            StatusCodes.Status403Forbidden => SharedKernelErrorCodes.General.Forbidden,
            StatusCodes.Status404NotFound => SharedKernelErrorCodes.General.NotFound,
            _ => null,
        };

        if (code is null)
        {
            return Task.CompletedTask;
        }

        var responses = context.HttpContext.RequestServices.GetRequiredService<ErrorResponseFactory>();
        return responses.WriteAsync(context.HttpContext, new Error(code));
    }
}
