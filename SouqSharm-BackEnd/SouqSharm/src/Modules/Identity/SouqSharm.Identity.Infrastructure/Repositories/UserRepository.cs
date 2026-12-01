using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class UserRepository(AccountsDbContext context) : IUserRepository
{
    // Polymorphic: EF returns Individual or Store, with that type's children.
    private IQueryable<User> Users => context.Users
        .Include(u => ((Individual)u).Addresses)
        .Include(u => ((Individual)u).JobSeekerProfile)
        .Include(u => ((Store)u).Activities)
        .AsSplitQuery();

    public Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken = default) =>
        Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
        Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default) =>
        context.Users.AnyAsync(u => u.Email == email, cancellationToken);

    public Task<User?> GetByPhoneAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default) =>
        Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);

    public Task ReloadAsync(User user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        return context.Entry(user).ReloadAsync(cancellationToken);
    }

    public void Remove(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        context.Users.Remove(user);
    }

    public Task<bool> PhoneExistsAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default) =>
        context.Users.AnyAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);
}
