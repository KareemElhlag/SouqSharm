using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Messaging;

/// <summary>
/// Validates one command or query before its handler runs (the Validation behavior in the handler pipeline).
/// Implementations live with the message's module; the FluentValidation adapter is in Api.Shared so the
/// SharedKernel stays free of validation-library references. A failed result must carry a
/// <see cref="ValidationError"/> (or a single field error) and the handler is never invoked.
/// Register one per validated message; several validators for one message all run and their errors merge.
/// </summary>
public interface IMessageValidator<in TMessage>
{
    Task<Result> ValidateAsync(TMessage message, CancellationToken cancellationToken);
}
