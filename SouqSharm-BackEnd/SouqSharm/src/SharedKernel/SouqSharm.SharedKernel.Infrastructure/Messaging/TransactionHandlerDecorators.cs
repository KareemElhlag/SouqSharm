using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Messaging;

// The Transaction behavior: wraps command handlers whose command implements ITransactionalCommand.
// It runs the handler inside ExecuteInTransactionAsync on the handler's own module unit of work, so every
// save in the handler (and in ambient-joining contexts such as notifications) commits or rolls back together.
// Pipeline order is Logging(Transaction(handler)): a conflict the transaction turns into a failed Result is
// still logged as a failure with its error code.
//
// MaxRetries is 0 on purpose: ExecuteInTransactionAsync can replay its delegate, and replaying a whole
// handler is only safe when the handler was written for it (loads inside, no side effects). Handlers that
// want retry, locks, a higher isolation level or commit-on-failure manage their own transaction explicitly
// and stay unmarked. A nested ExecuteInTransactionAsync call from a marked handler joins this transaction.

internal sealed class TransactionCommandHandler<TCommand>(
    ICommandHandler<TCommand> inner,
    IUnitOfWork unitOfWork) : ICommandHandler<TCommand>
    where TCommand : ICommand, ITransactionalCommand
{
    public Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(
            ct => inner.HandleAsync(command, ct),
            TransactionBehaviorOptions.Value,
            cancellationToken);
}

internal sealed class TransactionCommandHandler<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IUnitOfWork unitOfWork) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>, ITransactionalCommand
{
    public Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(
            ct => inner.HandleAsync(command, ct),
            TransactionBehaviorOptions.Value,
            cancellationToken);
}

internal static class TransactionBehaviorOptions
{
    public static readonly TransactionOptions Value = new() { MaxRetries = 0, RetryOnConflict = false };
}
