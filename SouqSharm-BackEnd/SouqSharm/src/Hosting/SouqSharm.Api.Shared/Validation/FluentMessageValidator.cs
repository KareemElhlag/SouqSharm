using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Validation;

/// <summary>
/// Adapts a FluentValidation <see cref="IValidator{TMessage}"/> to the pipeline's
/// <see cref="IMessageValidator{TMessage}"/>, mapping failures to catalog errors exactly like the MVC
/// filter did, so a message is validated the same way whether it arrives through MVC, a job or a module.
/// </summary>
public sealed class FluentMessageValidator<TMessage>(IValidator<TMessage> validator)
    : IMessageValidator<TMessage>
{
    public async Task<Result> ValidateAsync(TMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var result = await validator.ValidateAsync(message, cancellationToken).ConfigureAwait(false);
        return result.IsValid
            ? Result.Success()
            : Result.Failure(new ValidationError(result.Errors.Select(ValidationFailureMapper.ToError)));
    }
}

public static class MessageValidationServiceCollectionExtensions
{
    /// <summary>
    /// Registers a FluentValidation validator for one command/query message with the Validation behavior.
    /// This is the one registration a validated message needs; the MVC filter deliberately skips messages
    /// so rules never run twice.
    /// </summary>
    public static IServiceCollection AddMessageValidator<TMessage, TValidator>(this IServiceCollection services)
        where TValidator : class, IValidator<TMessage>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IValidator<TMessage>, TValidator>();
        services.AddScoped<IMessageValidator<TMessage>, FluentMessageValidator<TMessage>>();
        return services;
    }
}
