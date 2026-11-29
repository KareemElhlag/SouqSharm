namespace SouqSharm.SharedKernel.Messaging;

// Use-case messages (no MediatR — see ADR-0005). A command changes state; a query only reads.
// Handlers always return Result, so business failures flow to the unified error response.

/// <summary>A command that returns no value (e.g. DeleteProduct).</summary>
public interface ICommand;

/// <summary>A command that returns a value (e.g. CreateProduct → ProductId).</summary>
public interface ICommand<TResponse>;

/// <summary>A read-only request (e.g. GetProductById → ProductResponse).</summary>
public interface IQuery<TResponse>;
