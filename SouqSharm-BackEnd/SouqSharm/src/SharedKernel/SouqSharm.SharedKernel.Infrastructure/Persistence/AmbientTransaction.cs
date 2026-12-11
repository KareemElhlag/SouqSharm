using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Marks a module DbContext whose saves join the transaction another module has open in the same request
/// (<see cref="ModuleDbContext.ExecuteInTransactionAsync{TResult}(Func{CancellationToken, Task{TResult}}, Abstractions.TransactionOptions?, CancellationToken)"/>),
/// so both modules' rows commit or roll back together. Outside such a transaction it saves on its own as usual.
/// Opt-in: the audit trail and the other modules keep their own transactions.
/// </summary>
public interface IJoinsAmbientTransaction;

/// <summary>
/// The transaction a module has open in this scope (request or job), shared with the contexts that join it
/// (<see cref="IJoinsAmbientTransaction"/>). One per scope: the first module that opens a transaction owns it.
/// </summary>
public sealed class AmbientTransaction
{
    private readonly List<DbContext> _participants = [];
    private readonly List<Func<CancellationToken, Task>> _postCommitActions = [];

    internal DbContext? Owner { get; private set; }

    internal DbTransaction? Transaction { get; private set; }

    internal bool TryOpen(DbContext owner, DbTransaction transaction)
    {
        if (Owner is not null)
        {
            return false;
        }

        Owner = owner;
        Transaction = transaction;
        _participants.Clear();
        _postCommitActions.Clear();
        return true;
    }

    internal void Joined(DbContext participant)
    {
        if (!_participants.Contains(participant))
        {
            _participants.Add(participant);
        }
    }

    /// <summary>
    /// A participant's side effect for after the shared transaction commits (e.g. a realtime push for a
    /// notification saved inside it): the owner runs these once it commits, and a rollback drops them.
    /// </summary>
    internal void EnqueuePostCommitAction(Func<CancellationToken, Task> action) => _postCommitActions.Add(action);

    /// <summary>The shared transaction rolled back: what the participants saved in it is gone, so they forget it too.</summary>
    internal void RolledBack()
    {
        foreach (var participant in _participants)
        {
            participant.ChangeTracker.Clear();
        }

        _participants.Clear();
        _postCommitActions.Clear();
    }

    /// <summary>Closes the ambient transaction and hands the participants' post-commit actions to the owner.</summary>
    internal IReadOnlyList<Func<CancellationToken, Task>> Close(DbContext owner)
    {
        if (!ReferenceEquals(Owner, owner))
        {
            return [];
        }

        Owner = null;
        Transaction = null;
        _participants.Clear();
        var actions = _postCommitActions.ToArray();
        _postCommitActions.Clear();
        return actions;
    }
}

/// <summary>
/// The connection of a context that joins ambient transactions: created per scope and not owned by the context, so the
/// context can switch to the ambient transaction's connection for one save and come back to it afterwards.
/// </summary>
internal sealed class OwnConnection<TContext> : IDisposable
    where TContext : DbContext
{
    public OwnConnection(string connectionString) => Connection = new NpgsqlConnection(connectionString);

    public NpgsqlConnection Connection { get; }

    public void Dispose() => Connection.Dispose();
}
