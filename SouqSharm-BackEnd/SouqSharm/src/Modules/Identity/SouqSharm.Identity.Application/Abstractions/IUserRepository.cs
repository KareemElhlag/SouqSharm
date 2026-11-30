using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>Any account (individual or store) — used by login, password and account-status use cases.</summary>
public interface IUserRepository
{
    /// <summary>Loads the full aggregate (addresses, job seeker profile or activities).</summary>
    Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken = default);

    /// <summary>Case-insensitive.</summary>
    Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default);

    /// <summary>Case-insensitive; deleted accounts do not count.</summary>
    Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default);

    Task<bool> PhoneExistsAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default);

    Task<User?> GetByPhoneAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Re-reads the account row from the database (after a <c>ConcurrencyConflictException</c>): the tracked aggregate
    /// gets the latest values and row version, so the change can be applied again on top of the other request's.
    /// </summary>
    Task ReloadAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>Soft delete (frees the email and phone for a new account).</summary>
    void Remove(User user);
}
