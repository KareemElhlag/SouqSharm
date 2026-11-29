using SouqSharm.Identity.Domain.Stores.Events;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Stores;

/// <summary>
/// A store account (table identity.stores): everything is built around its name and activities.
/// It sells / offers / rents through its activities; it never buys or seeks jobs.
/// The owner's name is recorded, but the store is the account.
/// </summary>
public sealed class Store : User
{
    public const int MaxActivities = 10;
    public const int MaxOwnerNameLength = 150;

    private readonly List<StoreActivity> _activities = [];

    private Store(
        UserId id,
        Email email,
        PhoneNumber phoneNumber,
        string passwordHash,
        LanguageCode language,
        StoreNumber storeNumber,
        LocalizedText storeName,
        string ownerName)
        : base(id, AccountType.Store, email, phoneNumber, passwordHash, language)
    {
        StoreNumber = storeNumber;
        StoreName = storeName;
        OwnerName = ownerName;
        VerificationStatus = StoreVerificationStatus.Draft;
    }

    /// <summary>Required by EF Core.</summary>
    private Store()
    {
        StoreNumber = null!;
        StoreName = null!;
        OwnerName = string.Empty;
    }

    public StoreNumber StoreNumber { get; private set; }

    public LocalizedText StoreName { get; private set; }

    public string OwnerName { get; private set; }

    public string? CommercialRegistrationNo { get; private set; }

    public string? TaxNumber { get; private set; }

    public string? City { get; private set; }

    public string? Address { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    public string? LogoFileKey { get; private set; }

    public string? CoverFileKey { get; private set; }

    public StoreVerificationStatus VerificationStatus { get; private set; }

    public DateTimeOffset? SubmittedAtUtc { get; private set; }

    public DateTimeOffset? VerifiedAtUtc { get; private set; }

    public Guid? VerifiedBy { get; private set; }

    public string? RejectionReason { get; private set; }

    public IReadOnlyCollection<StoreActivity> Activities => _activities.AsReadOnly();

    /// <summary>Registration = owner name + store name + first activity (its type) + login data.</summary>
    public static Result<Store> Register(
        Email email,
        PhoneNumber phoneNumber,
        string passwordHash,
        LanguageCode language,
        StoreNumber storeNumber,
        LocalizedText storeName,
        string ownerName,
        ActivityCode firstActivity,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(storeNumber);
        ArgumentNullException.ThrowIfNull(storeName);
        ArgumentNullException.ThrowIfNull(firstActivity);

        var owner = ownerName?.Trim();
        if (string.IsNullOrEmpty(owner) || owner.Length > MaxOwnerNameLength || TextRules.HasUnsafeCharacters(owner))
        {
            return Result.Failure<Store>(StoreErrors.OwnerNameInvalid(MaxOwnerNameLength));
        }

        if (StoreNamePolicy.IsReserved(storeName))
        {
            return Result.Failure<Store>(StoreErrors.NameReserved);
        }

        var store = new Store(UserId.New(), email, phoneNumber, passwordHash, language, storeNumber, storeName, owner);
        store._activities.Add(StoreActivity.Create(firstActivity, now));
        store.Raise(new StoreRegistered(store.Id, storeNumber.Value, now));
        store.Raise(new StoreActivityAdded(store.Id, firstActivity.Value, now));
        return store;
    }

    /// <summary>True only when the store and this activity are both active — the check every selling module uses.</summary>
    public bool CanOperate(ActivityCode activity) =>
        Status == UserStatus.Active
        && VerificationStatus == StoreVerificationStatus.Active
        && _activities.Exists(a => a.Code == activity && a.Status == ActivityStatus.Active);

    public Result Rename(LocalizedText storeName)
    {
        ArgumentNullException.ThrowIfNull(storeName);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (StoreNamePolicy.IsReserved(storeName))
        {
            return StoreErrors.NameReserved;
        }

        StoreName = storeName;
        return Result.Success();
    }

    public Result UpdateDetails(StoreDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        CommercialRegistrationNo = Trimmed(details.CommercialRegistrationNo);
        TaxNumber = Trimmed(details.TaxNumber);
        City = Trimmed(details.City);
        Address = Trimmed(details.Address);
        Latitude = details.Latitude;
        Longitude = details.Longitude;
        LogoFileKey = Trimmed(details.LogoFileKey);
        CoverFileKey = Trimmed(details.CoverFileKey);
        return Result.Success();
    }

    // ---------- Activities ----------

    public Result AddActivity(ActivityCode activity, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var editable = EnsureEditable();
        if (editable.IsFailure)
        {
            return editable;
        }

        if (_activities.Exists(a => a.Code == activity))
        {
            return StoreErrors.ActivityAlreadyAdded(activity);
        }

        if (_activities.Count >= MaxActivities)
        {
            return StoreErrors.TooManyActivities(MaxActivities);
        }

        _activities.Add(StoreActivity.Create(activity, now));
        Raise(new StoreActivityAdded(Id, activity.Value, now));
        return Result.Success();
    }

    /// <summary>Called when the activity's module saved a complete profile for this store.</summary>
    public Result MarkActivityProfileCompleted(ActivityCode activity)
    {
        var found = FindActivity(activity);
        if (found.IsFailure)
        {
            return found;
        }

        found.Value.MarkProfileCompleted();
        return Result.Success();
    }

    /// <summary>
    /// For an activity added after the store became active. Activities that need no approval
    /// (<paramref name="requiresApproval"/> = false, from activity_types) go live immediately.
    /// </summary>
    public Result SubmitActivity(ActivityCode activity, bool requiresApproval, DateTimeOffset now)
    {
        if (VerificationStatus != StoreVerificationStatus.Active)
        {
            return StoreErrors.NotActive;
        }

        var found = FindActivity(activity);
        if (found.IsFailure)
        {
            return found;
        }

        var item = found.Value;
        if (!item.ProfileCompleted)
        {
            return StoreErrors.ActivityProfileIncomplete(activity);
        }

        if (item.Status is not (ActivityStatus.Draft or ActivityStatus.Rejected))
        {
            return StoreErrors.ActivityInvalidTransition(activity, item.Status, ActivityStatus.PendingApproval);
        }

        if (requiresApproval)
        {
            item.Submit(now);
        }
        else
        {
            item.Activate(now);
            Raise(new StoreActivityActivated(Id, activity.Value, now));
        }

        return Result.Success();
    }

    public Result ApproveActivity(ActivityCode activity, DateTimeOffset now)
    {
        var found = FindActivity(activity);
        if (found.IsFailure)
        {
            return found;
        }

        if (found.Value.Status != ActivityStatus.PendingApproval)
        {
            return StoreErrors.ActivityInvalidTransition(activity, found.Value.Status, ActivityStatus.Active);
        }

        found.Value.Activate(now);
        Raise(new StoreActivityActivated(Id, activity.Value, now));
        return Result.Success();
    }

    public Result RejectActivity(ActivityCode activity, string reason, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return StoreErrors.RejectionReasonRequired;
        }

        var found = FindActivity(activity);
        if (found.IsFailure)
        {
            return found;
        }

        if (found.Value.Status != ActivityStatus.PendingApproval)
        {
            return StoreErrors.ActivityInvalidTransition(activity, found.Value.Status, ActivityStatus.Rejected);
        }

        found.Value.Reject(reason.Trim());
        Raise(new StoreActivityRejected(Id, activity.Value, reason.Trim(), now));
        return Result.Success();
    }

    // ---------- Verification lifecycle ----------

    /// <summary>Draft/Rejected → PendingVerification. Needs at least one activity with a completed profile.</summary>
    public Result SubmitForVerification(DateTimeOffset now)
    {
        if (VerificationStatus is not (StoreVerificationStatus.Draft or StoreVerificationStatus.Rejected))
        {
            return StoreErrors.InvalidTransition(VerificationStatus, StoreVerificationStatus.PendingVerification);
        }

        if (!_activities.Exists(a => a.ProfileCompleted))
        {
            return StoreErrors.NoCompletedActivity;
        }

        VerificationStatus = StoreVerificationStatus.PendingVerification;
        SubmittedAtUtc = now;
        RejectionReason = null;

        foreach (var activity in _activities.Where(a => a.ProfileCompleted && (a.Status is ActivityStatus.Draft or ActivityStatus.Rejected)))
        {
            activity.Submit(now);
        }

        Raise(new StoreSubmittedForVerification(Id, now));
        return Result.Success();
    }

    /// <summary>PendingVerification → Active; activities waiting for approval go live with the store.</summary>
    public Result Approve(Guid approvedBy, DateTimeOffset now)
    {
        if (VerificationStatus != StoreVerificationStatus.PendingVerification)
        {
            return StoreErrors.InvalidTransition(VerificationStatus, StoreVerificationStatus.Active);
        }

        VerificationStatus = StoreVerificationStatus.Active;
        VerifiedAtUtc = now;
        VerifiedBy = approvedBy;

        foreach (var activity in _activities.Where(a => a.Status == ActivityStatus.PendingApproval))
        {
            activity.Activate(now);
            Raise(new StoreActivityActivated(Id, activity.Code.Value, now));
        }

        Raise(new StoreApproved(Id, approvedBy, now));
        return Result.Success();
    }

    /// <summary>PendingVerification → Rejected (reason required). The store can fix and resubmit.</summary>
    public Result Reject(string reason, DateTimeOffset now)
    {
        if (VerificationStatus != StoreVerificationStatus.PendingVerification)
        {
            return StoreErrors.InvalidTransition(VerificationStatus, StoreVerificationStatus.Rejected);
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return StoreErrors.RejectionReasonRequired;
        }

        VerificationStatus = StoreVerificationStatus.Rejected;
        RejectionReason = reason.Trim();

        foreach (var activity in _activities.Where(a => a.Status == ActivityStatus.PendingApproval))
        {
            activity.ReturnToDraft();
        }

        Raise(new StoreRejected(Id, RejectionReason, now));
        return Result.Success();
    }

    public Result SuspendStore(string reason, DateTimeOffset now)
    {
        if (VerificationStatus != StoreVerificationStatus.Active)
        {
            return StoreErrors.InvalidTransition(VerificationStatus, StoreVerificationStatus.Suspended);
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return StoreErrors.RejectionReasonRequired;
        }

        VerificationStatus = StoreVerificationStatus.Suspended;
        Raise(new StoreSuspended(Id, reason.Trim(), now));
        return Result.Success();
    }

    public Result ReinstateStore(DateTimeOffset now)
    {
        if (VerificationStatus != StoreVerificationStatus.Suspended)
        {
            return StoreErrors.InvalidTransition(VerificationStatus, StoreVerificationStatus.Active);
        }

        VerificationStatus = StoreVerificationStatus.Active;
        Raise(new StoreReinstated(Id, now));
        return Result.Success();
    }

    public Result CloseStore(DateTimeOffset now)
    {
        if (VerificationStatus == StoreVerificationStatus.Closed)
        {
            return StoreErrors.InvalidTransition(VerificationStatus, StoreVerificationStatus.Closed);
        }

        VerificationStatus = StoreVerificationStatus.Closed;
        Raise(new StoreClosed(Id, now));
        return Result.Success();
    }

    private Result EnsureEditable() =>
        VerificationStatus is StoreVerificationStatus.Suspended or StoreVerificationStatus.Closed
            ? StoreErrors.NotEditable
            : Result.Success();

    private Result<StoreActivity> FindActivity(ActivityCode activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var found = _activities.Find(a => a.Code == activity);
        return found is null ? Result.Failure<StoreActivity>(StoreErrors.ActivityNotFound(activity)) : found;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
