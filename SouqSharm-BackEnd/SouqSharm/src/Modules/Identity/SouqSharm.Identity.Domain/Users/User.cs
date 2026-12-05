using SouqSharm.Identity.Domain.Users.Events;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Users;

/// <summary>
/// The login part shared by every account type (table identity.users).
/// <see cref="Individuals.Individual"/>, <see cref="Merchants.Merchant"/> and <see cref="Staff.StaffMember"/> inherit from it (EF Core TPT).
/// Password hashing happens outside the domain; the domain only stores the hash.
/// </summary>
[Audited]
public abstract class User : AggregateRoot<UserId>, IAuditable, ISoftDeletable
{
    public const int MaxFailedLoginAttempts = 5;
    public const int MaxSuspensionReasonLength = 1000;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    protected User(
        UserId id,
        AccountType accountType,
        Email? email,
        PhoneNumber? phoneNumber,
        string passwordHash,
        LanguageCode preferredLanguage)
        : base(id)
    {
        if (email is null && phoneNumber is null)
        {
            throw new ArgumentException("An account needs an email or a phone number.", nameof(email));
        }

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
        PasswordHash = string.Empty;
    }

    public AccountType AccountType { get; private set; }

    /// <summary>Null only for a merchant who signed up with a phone (at least one of email/phone is always set).</summary>
    public Email? Email { get; private set; }

    /// <summary>Null only for a merchant who signed up with an email.</summary>
    public PhoneNumber? PhoneNumber { get; private set; }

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

    /// <summary>Why the account is suspended (null when not suspended).</summary>
    public string? SuspensionReason { get; private set; }

    /// <summary>The team member who suspended the account.</summary>
    public Guid? SuspendedBy { get; private set; }

    public DateTimeOffset? SuspendedAtUtc { get; private set; }

    /// <summary>Version of the terms & privacy policy the user accepted (e.g. "2026-11"), with the time of acceptance.</summary>
    public string? AcceptedTermsVersion { get; private set; }

    public DateTimeOffset? TermsAcceptedAtUtc { get; private set; }

    /// <summary>Owns the email or the phone (confirmed by a code). Unverified accounts cannot pay or receive money.</summary>
    public bool IsVerified => EmailConfirmed || PhoneConfirmed;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAtUtc { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAtUtc { get; private set; }

    public bool IsLockedOut(DateTimeOffset now) => LockoutEndUtc > now;

    /// <summary>
    /// Registered but never verified for longer than <paramref name="ttl"/>: the email/phone may belong to someone else,
    /// so a new registration with them releases this account instead of being blocked by it.
    /// </summary>
    public bool IsAbandonedRegistration(DateTimeOffset now, TimeSpan ttl) =>
        !IsVerified && LastLoginAtUtc is null && CreatedAtUtc != default && CreatedAtUtc + ttl < now;

    public void AcceptTerms(string version, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        AcceptedTermsVersion = version.Trim();
        TermsAcceptedAtUtc = now;
    }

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

    /// <summary>
    /// Forgot-password reset (the code proved the user owns the email/phone): new password, new security stamp
    /// (every session ends), and the lockout is cleared — the attacker who caused it no longer locks the owner out.
    /// </summary>
    public void ResetPassword(string newPasswordHash, DateTimeOffset now)
    {
        ChangePassword(newPasswordHash, now);
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    /// <summary>Same password, stronger hash (after a successful login). Sessions stay valid: the stamp does not change.</summary>
    public void UpgradePasswordHash(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
    }

    public void ConfirmEmail() => EmailConfirmed = true;

    public void ConfirmPhone() => PhoneConfirmed = true;

    public void ChangePreferredLanguage(LanguageCode language) => PreferredLanguage = language;

    /// <summary>
    /// Stops the account: sign-in and refresh are refused, and the new security stamp ends every session.
    /// The reason and the team member who did it are kept until the account is reactivated.
    /// </summary>
    public Result Suspend(string? reason, Guid actorId, DateTimeOffset now)
    {
        if (Status != UserStatus.Active)
        {
            return UserErrors.InvalidTransition(Status, UserStatus.Suspended);
        }

        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxSuspensionReasonLength)
        {
            return UserErrors.ReasonRequired(MaxSuspensionReasonLength);
        }

        Status = UserStatus.Suspended;
        SuspensionReason = text;
        SuspendedBy = actorId;
        SuspendedAtUtc = now;
        SecurityStamp = Guid.NewGuid();
        Raise(new UserSuspended(Id, text, actorId, now));
        return Result.Success();
    }

    public Result Reactivate(Guid actorId, DateTimeOffset now)
    {
        if (Status != UserStatus.Suspended)
        {
            return UserErrors.InvalidTransition(Status, UserStatus.Active);
        }

        Status = UserStatus.Active;
        SuspensionReason = null;
        SuspendedBy = null;
        SuspendedAtUtc = null;
        Raise(new UserReactivated(Id, actorId, now));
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
