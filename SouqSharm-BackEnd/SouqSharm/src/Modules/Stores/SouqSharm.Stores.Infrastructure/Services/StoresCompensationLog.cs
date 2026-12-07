using Microsoft.Extensions.Logging;
using SouqSharm.Stores.Application.Abstractions;

namespace SouqSharm.Stores.Infrastructure.Services;

/// <summary><see cref="IStoresCompensationLog"/> on the application log (warning for an undo, error for a failed one).</summary>
internal sealed partial class StoresCompensationLog(ILogger<StoresCompensationLog> logger) : IStoresCompensationLog
{
    public void Undone(string operation, Guid storeId, Guid ownerId, string cause) =>
        LogUndone(operation, storeId, ownerId, cause);

    public void UndoFailed(string operation, Guid storeId, Guid ownerId, string cause, string failure, Exception? exception) =>
        LogUndoFailed(exception, operation, storeId, ownerId, cause, failure);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "{Operation}: the store {StoreId} change did not commit ({Cause}); the owner {OwnerId} account change was undone.")]
    private partial void LogUndone(string operation, Guid storeId, Guid ownerId, string cause);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "{Operation} ROLLBACK FAILED: the store {StoreId} change did not commit ({Cause}) and undoing the owner {OwnerId} account change failed ({Failure}). The store is unchanged, the account keeps the new state. Retrying the same command is safe: the account step is skipped and requests already on hold are not held again.")]
    private partial void LogUndoFailed(Exception? exception, string operation, Guid storeId, Guid ownerId, string cause, string failure);
}
