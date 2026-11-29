using SouqSharm.Identity.Domain.Users.Events;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Users;

/// <summary>
/// The login part shared by every account type (table identity.users).
/// <see cref="Individuals.Individual"/> and <see cref="Stores.Store"/> inherit from it (EF Core TPT).
/// Password hashing happens outside the domain; the domain only stores the hash.
/// </summary>
public abstract class User : AggregateRoot<UserId>, IAuditable, ISoftDeletable
{
    public const int MaxFailedLoginAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    protected User(
        UserId id,
        AccountType accountType,
        Email email,
        PhoneNumber phoneNumber,
        string passwordHash,
        LanguageCode preferredLanguage)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(phoneNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        AccountType = accountType;
        Email = email;
        PhoneNumber = phoneNumber;
        PasswordHash = passwordHash;
        PreferredLanguage = preferredLanguage;
        Status = UserStatus.Active;
        SecurityStamp = Guid.NewGuid();
    }

    /// <summary>Required by EF Core.</summary>
    protected User()
    {
        Email = null!;
        PhoneNumber = null!;
        PasswordHash = string.Empty;
    }

    public AccountType AccountType { get; private set; }

    public Email Email { get; private set; }

    public PhoneNumber PhoneNumber { get; private set; }

    public string PasswordHash { get; private set; }

    public UserStatus Status { get; private set; }

    public LanguageCode PreferredLanguage { get; private set; }

    public bool EmailConfirmed { get; private set; }

    public bool PhoneConfirmed { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutEndUtc { get; private set; }

    /// <summary>Changes on password change: tokens issued with an older stamp are rejected.</summary>
    public Guid SecurityStamp { get; private set; }

    public DateTimeOffset? LastLoginAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAtUtc { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAtUtc { get; private set; }

    public bool IsLockedOut(DateTimeOffset now) => LockoutEndUtc > now;

    /// <summary>Checked before the password: suspended, closed or locked accounts cannot sign in.</summary>
    public Result EnsureCanSignIn(DateTimeOffset now)
    {
        if (Status == UserStatus.Suspended)
        {
            return UserErrors.Suspended;
        }

        if (Status == UserStatus.Closed)
        {
            return UserErrors.Closed;
        }

        if (IsLockedOut(now))
        {
            return UserErrors.LockedOut(LockoutEndUtc!.Value);
        }

        return Result.Success();
    }

    public void RecordSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        LastLoginAtUtc = now;
    }

    /// <summary>After <see cref="MaxFailedLoginAttempts"/> failures the account is locked for <see cref="LockoutDuration"/>.</summary>
    public void RecordFailedLogin(DateTimeOffset now)
    {
        FailedLoginCount++;
        if (FailedLoginCount < MaxFailedLoginAttempts)
        {
            return;
        }

        FailedLoginCount = 0;
        LockoutEndUtc = now + LockoutDuration;
        Raise(new UserLockedOut(Id, LockoutEndUtc.Value, now));
    }

    public void ChangePassword(string newPasswordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
        SecurityStamp = Guid.NewGuid();
        Raise(new PasswordChanged(Id, now));
    }

    public void ConfirmEmail() => EmailConfirmed = true;

    public void ConfirmPhone() => PhoneConfirmed = true;

    public void ChangePreferredLanguage(LanguageCode language) => PreferredLanguage = language;

    public Result Suspend(DateTimeOffset now)
    {
        if (Status != UserStatus.Active)
        {
            return UserErrors.InvalidTransition(Status, UserStatus.Suspended);
        }

        Status = UserStatus.Suspended;
        Raise(new UserSuspended(Id, now));
        return Result.Success();
    }

    public Result Reactivate(DateTimeOffset now)
    {
        if (Status != UserStatus.Suspended)
        {
            return UserErrors.InvalidTransition(Status, UserStatus.Active);
        }

        Status = UserStatus.Active;
        Raise(new UserReactivated(Id, now));
        return Result.Success();
    }

    public Result Close(DateTimeOffset now)
    {
        if (Status == UserStatus.Closed)
        {
            return UserErrors.InvalidTransition(Status, UserStatus.Closed);
        }

        Status = UserStatus.Closed;
        Raise(new UserClosed(Id, now));
        return Result.Success();
    }
}
