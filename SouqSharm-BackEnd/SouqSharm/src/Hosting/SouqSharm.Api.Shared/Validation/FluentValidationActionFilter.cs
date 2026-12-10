using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Validation;

/// <summary>
/// Global MVC filter: every non-message action argument that has a registered <see cref="IValidator{T}"/>
/// is validated before the action runs. Command/query messages are skipped on purpose: the Validation
/// behavior in the handler pipeline validates them (also when dispatched outside MVC), so rules run once.
/// Failures become 400 GEN.Validation with one entry per field (VAL.* or the module key from WithErrorCode).
/// </summary>
internal sealed class FluentValidationActionFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var errors = new List<Error>();
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null || IsMessage(argument.GetType()))
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (services.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var validationContext = new ValidationContext<object>(argument);
            var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);
            errors.AddRange(result.Errors.Select(ValidationFailureMapper.ToError));
        }

        if (errors.Count > 0)
        {
            context.Result = ApiControllerBase.Failure(new ValidationError(errors));
            return;
        }

        await next();
    }

    private static bool IsMessage(Type type) =>
        type.GetInterfaces().Any(i =>
            i == typeof(ICommand)
            || (i.IsGenericType
                && (i.GetGenericTypeDefinition() == typeof(ICommand<>)
                    || i.GetGenericTypeDefinition() == typeof(IQuery<>))));
}
