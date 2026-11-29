using FluentValidation;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Validation;

/// <summary>
/// Validates the <typeparamref name="TRequest"/> argument with its FluentValidation validator before the handler runs.
/// Failures become one GEN.Validation response whose errors carry catalog keys and field names.
/// </summary>
internal sealed class ValidationFilter<TRequest>(IValidator<TRequest> validator) : IEndpointFilter
    where TRequest : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (request is null)
        {
            return await next(context);
        }

        var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
        if (result.IsValid)
        {
            return await next(context);
        }

        return new ValidationError(result.Errors.Select(ValidationFailureMapper.ToError)).ToProblem();
    }
}
