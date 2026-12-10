namespace SouqSharm.SharedKernel.Messaging;

// Use-case messages (no MediatR — see ADR-0005). A command changes state; a query only reads.
// Handlers always return Result, so business failures flow to the unified error response.

/// <summary>A command that returns no value (e.g. DeleteProduct).</summary>
public interface ICommand;

/// <summary>A command that returns a value (e.g. CreateProduct → ProductId).</summary>
public interface ICommand<TResponse>;

/// <summary>A read-only request (e.g. GetProductById → ProductResponse).</summary>
public interface IQuery<TResponse>;

/// <summary>
/// Opt-in marker: the command handler runs inside one database transaction on its own module's unit of work
/// (the Transaction behavior in the handler pipeline). Success commits; a failed <c>Result</c> or an exception
/// rolls back everything the handler saved, including ambient-joining contexts such as notifications.
/// <para>
/// Mark a command only when the whole handler is safe inside one short transaction: it loads what it changes,
/// does no slow work (password hashing, HTTP, file storage) and has no side effect that must survive a failure
/// (e.g. counting a wrong one-time code). Commands that manage their own transaction with specific options
/// (retry, locks, isolation, commit-on-failure) stay unmarked and keep calling
/// <c>IUnitOfWork.ExecuteInTransactionAsync</c> explicitly; a nested call from a marked handler joins the
/// behavior's transaction and its options are ignored. The behavior never replays the handler on a conflict.
/// </para>
/// </summary>
public interface ITransactionalCommand;
