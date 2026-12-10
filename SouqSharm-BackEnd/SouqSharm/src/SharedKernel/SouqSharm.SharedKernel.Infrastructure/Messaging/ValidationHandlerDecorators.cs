using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Messaging;

// The Validation behavior: runs every IMessageValidator<TMessage> registered for the message before the
// handler, merging their errors into one ValidationError. Pipeline order is
// Logging(Validation(Transaction(handler))): an invalid message never opens a transaction and never
// reaches the handler, whether it arrived through MVC or was dispatched from a job or another module.
// Messages without a validator pass straight through.

internal sealed class ValidationCommandHandler<TCommand>(
    ICommandHandler<TCommand> inner,
    IEnumerable<IMessageValidator<TCommand>> validators) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var validation = await MessageValidation.ValidateAsync(validators, command, cancellationToken)
            .ConfigureAwait(false);
        return validation.IsFailure
            ? validation
            : await inner.HandleAsync(command, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ValidationCommandHandler<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IEnumerable<IMessageValidator<TCommand>> validators) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var validation = await MessageValidation.ValidateAsync(validators, command, cancellationToken)
            .ConfigureAwait(false);
        return validation.IsFailure
            ? Result.Failure<TResponse>(validation.Error)
            : await inner.HandleAsync(command, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ValidationQueryHandler<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner,
    IEnumerable<IMessageValidator<TQuery>> validators) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken)
    {
        var validation = await MessageValidation.ValidateAsync(validators, query, cancellationToken)
            .ConfigureAwait(false);
        return validation.IsFailure
            ? Result.Failure<TResponse>(validation.Error)
            : await inner.HandleAsync(query, cancellationToken).ConfigureAwait(false);
    }
}

internal static class MessageValidation
{
    public static async Task<Result> ValidateAsync<TMessage>(
        IEnumerable<IMessageValidator<TMessage>> validators,
        TMessage message,
        CancellationToken cancellationToken)
    {
        List<Error>? errors = null;
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(message, cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                continue;
            }

            errors ??= [];
            if (result.Error is ValidationError validationError)
            {
                errors.AddRange(validationError.Errors);
            }
            else
            {
                errors.Add(result.Error);
            }
        }

        return errors is null ? Result.Success() : Result.Failure(new ValidationError(errors));
    }
}
