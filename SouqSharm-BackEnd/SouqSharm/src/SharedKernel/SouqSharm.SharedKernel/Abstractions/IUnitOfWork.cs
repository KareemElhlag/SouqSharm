namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>Commits all changes of one business operation as a single transaction.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
