using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Domain.Stores;

/// <summary>
/// A store on the platform. Starts as <see cref="StoreStatus.Draft"/>; goes live only when the team has approved its
/// profile and an owner account is linked. Closed is final. Every status change is logged (who, why, when).
/// Listings (products, services, variants, extras, stock) live elsewhere and only ask <see cref="CanPublish"/>.
/// </summary>
public sealed partial class Store : AggregateRoot<StoreId>
{
    public const int MaxReasonLength = 1000;
    public const int MaxMedia = 30;

    private readonly List<StoreStatusChange> _statusHistory = [];
    private readonly List<StoreMembership> _members = [];
    private readonly List<ProfileRevision> _profileRevisions = [];
    private readonly List<StoreMedia> _media = [];

    private Store(StoreId id, StoreNumber number, StoreCategoryId categoryId, StoreCapabilities capabilities, Currency currency,
        Guid createdBy, DateTimeOffset now)
        : base(id)
    {
        Number = number;
        CategoryId = categoryId;
        Capabilities = capabilities;
        Currency = currency;
        Status = StoreStatus.Draft;
        CreatedBy = createdBy;
        CreatedAtUtc = now;
        SearchText = BuildSearchText();
    }

    /// <summary>Required by EF Core.</summary>
    private Store()
    {
        Number = null!;
        Currency = null!;
    }

    public StoreNumber Number { get; private set; }

    public StoreCategoryId CategoryId { get; private set; }

    public StoreCapabilities Capabilities { get; private set; }

    /// <summary>The one currency all of the store's prices use.</summary>
    public Currency Currency { get; private set; }

    public StoreStatus Status { get; private set; }

    /// <summary>The approved profile shown to customers; null until the first one is approved.</summary>
    public StoreProfile? Profile { get; private set; }

    public DirectContact? DirectContact { get; private set; }

    public StoreLocation? Location { get; private set; }

    /// <summary>
    /// True only after staff publish the written address (<see cref="SetAddressPublished"/>). Approving the profile never
    /// sets it; a changed or removed address clears it. Public responses show the address only while it is true.
    /// </summary>
    public bool AddressPublished { get; private set; }

    /// <summary>Whether the store may upload 360° photos/videos (team decision per store).</summary>
    public bool Allows360Media { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Lower-case store number and approved name in every language: what store searches match against.</summary>
    public string SearchText { get; private set; } = string.Empty;

    public IReadOnlyList<StoreStatusChange> StatusHistory => _statusHistory.AsReadOnly();

    public IReadOnlyList<StoreMembership> Members => _members.AsReadOnly();

    public IReadOnlyList<ProfileRevision> ProfileRevisions => _profileRevisions.AsReadOnly();

    public IReadOnlyList<StoreMedia> Media => _media.AsReadOnly();

    /// <summary>
    /// What customers see: approved photos only. 360° items also disappear (not deleted) while the store flag is off.
    /// </summary>
    public IEnumerable<StoreMedia> VisibleMedia =>
        _media.Where(m => m.Approval.IsApproved && (Allows360Media || m.Item.Kind != MediaKind.Panorama360));

    /// <summary>Photos waiting for the team.</summary>
    public IEnumerable<StoreMedia> PendingMedia => _media.Where(m => m.Approval.IsPending);

    public StoreMembership? Owner => _members.FirstOrDefault(m => m.Role == StoreRole.Owner);

    public ProfileRevision? PendingProfileEdit => _profileRevisions.FirstOrDefault(r => r.Approval.IsPending);

    public bool IsActive => Status == StoreStatus.Active;

    /// <summary>
    /// Creates a draft store. Capabilities start from the category's defaults; the first profile waits for approval.
    /// </summary>
    public static Result<Store> Create(StoreNumber number, StoreCategory category, Currency currency, StoreProfile profile,
        Guid createdBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(profile);

        var store = new Store(new StoreId(Guid.CreateVersion7(now)), number, category.Id, category.DefaultCapabilities, currency,
            createdBy, now);
        store.Raise(new StoreCreated(store.Id, number.Value, createdBy, now));
        store.AddRevision(profile, createdBy, now);
        return store;
    }

    /// <summary>True when the store is live and holds every requested capability (used by listings).</summary>
    public bool CanPublish(StoreCapabilities required) => IsActive && Capabilities.Allows(required);

    // ---- Status ----------------------------------------------------------------------------------------------

    public Result Activate(Guid actorId, DateTimeOffset now)
    {
        if (Status != StoreStatus.Draft)
        {
            return Refuse(StoreStatus.Active);
        }

        var ready = CheckReadyToGoLive();
        if (ready.IsFailure)
        {
            return ready;
        }

        ChangeStatus(StoreStatus.Active, reason: null, actorId, now);
        Raise(new StoreActivated(Id, actorId, now));
        return Result.Success();
    }

    public Result Suspend(string? reason, Guid actorId, DateTimeOffset now)
    {
        if (Status != StoreStatus.Active)
        {
            return Refuse(StoreStatus.Suspended);
        }

        var text = CleanReason(reason);
        if (text is null)
        {
            return StoreErrors.ReasonRequired(MaxReasonLength);
        }

        ChangeStatus(StoreStatus.Suspended, text, actorId, now);
        Raise(new StoreSuspended(Id, text, actorId, now));
        return Result.Success();
    }

    /// <summary>Back to Active after a suspension. The note is optional; the same go-live rules apply.</summary>
    public Result Restore(string? note, Guid actorId, DateTimeOffset now)
    {
        if (Status != StoreStatus.Suspended)
        {
            return Refuse(StoreStatus.Active);
        }

        if (note?.Trim().Length > MaxReasonLength)
        {
            return StoreErrors.ReasonRequired(MaxReasonLength);
        }

        var ready = CheckReadyToGoLive();
        if (ready.IsFailure)
        {
            return ready;
        }

        ChangeStatus(StoreStatus.Active, CleanReason(note), actorId, now);
        Raise(new StoreRestored(Id, actorId, now));
        return Result.Success();
    }

    /// <summary>Closes the store for good, from any state but Closed.</summary>
    public Result Close(string? reason, Guid actorId, DateTimeOffset now)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        var text = CleanReason(reason);
        if (text is null)
        {
            return StoreErrors.ReasonRequired(MaxReasonLength);
        }

        ChangeStatus(StoreStatus.Closed, text, actorId, now);
        Raise(new StoreClosed(Id, text, actorId, now));
        return Result.Success();
    }

    // ---- Owner -----------------------------------------------------------------------------------------------

    public Result LinkOwner(Guid userId, Guid actorId, DateTimeOffset now)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (Owner is not null)
        {
            return StoreErrors.OwnerAlreadyLinked;
        }

        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        _members.Add(new StoreMembership(userId, StoreRole.Owner, actorId, now));
        Raise(new StoreOwnerLinked(Id, userId, actorId, now));
        return Result.Success();
    }

    /// <summary>Removes the owner. Refused while Active: a live store always has someone responsible.</summary>
    public Result UnlinkOwner(Guid actorId, DateTimeOffset now)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        var owner = Owner;
        if (owner is null)
        {
            return StoreErrors.OwnerNotLinked;
        }

        if (IsActive)
        {
            return StoreErrors.OwnerRequiredWhileActive;
        }

        _members.Remove(owner);
        Raise(new StoreOwnerUnlinked(Id, owner.UserId, actorId, now));
        return Result.Success();
    }

    /// <summary>Hands the store to another account in one step (works while Active).</summary>
    public Result TransferOwner(Guid newUserId, Guid actorId, DateTimeOffset now)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        var owner = Owner;
        if (owner is null)
        {
            return StoreErrors.OwnerNotLinked;
        }

        ArgumentOutOfRangeException.ThrowIfEqual(newUserId, Guid.Empty);
        if (owner.UserId == newUserId)
        {
            return StoreErrors.OwnerAlreadyLinked;
        }

        _members.Remove(owner);
        _members.Add(new StoreMembership(newUserId, StoreRole.Owner, actorId, now));
        Raise(new StoreOwnerUnlinked(Id, owner.UserId, actorId, now, ReplacedByTransfer: true));
        Raise(new StoreOwnerLinked(Id, newUserId, actorId, now));
        return Result.Success();
    }

    // ---- Profile (approval) ----------------------------------------------------------------------------------

    /// <summary>Proposes a new profile. One waits at a time; the approved profile stays visible meanwhile.</summary>
    public Result<Guid> SubmitProfileEdit(StoreProfile proposed, Guid submittedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (PendingProfileEdit is not null)
        {
            return StoreErrors.EditPending;
        }

        return AddRevision(proposed, submittedBy, now).Id;
    }

    /// <summary>
    /// Approves the waiting revision. <paramref name="final"/> is the proposal completed by the team in every language the
    /// platform offers (<paramref name="requiredLanguages"/>, from the settings); <paramref name="revisionId"/> guards
    /// against approving a revision that was replaced meanwhile.
    /// </summary>
    public Result ApproveProfileEdit(Guid revisionId, StoreProfile final, IReadOnlyCollection<LanguageCode> requiredLanguages, Guid reviewerId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(requiredLanguages);
        var pending = FindPending(revisionId);
        if (pending.IsFailure)
        {
            return pending.Error;
        }

        if (final.FirstMissingLanguage(requiredLanguages) is { } missing)
        {
            return StoreErrors.TranslationMissing(missing);
        }

        // The team translates the merchant's texts; it cannot drop the description by leaving it out.
        if (pending.Value.Proposed.Description is not null && final.Description is null)
        {
            return StoreErrors.TranslationMissing(requiredLanguages.Count > 0 ? requiredLanguages.First() : pending.Value.Proposed.SourceLanguage);
        }

        var decided = pending.Value.Approval.Approve(reviewerId, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        pending.Value.Decide(decided.Value, final);
        Profile = final;
        SearchText = BuildSearchText();
        Raise(new StoreProfileEditApproved(Id, revisionId, reviewerId, now));
        return Result.Success();
    }

    /// <summary>
    /// Staff set the profile of a store with no owner (nobody else can propose one): the text goes through the same
    /// revision history, submitted and approved in one step. A store with an owner keeps the owner's proposal flow.
    /// A waiting revision is approved with <paramref name="final"/> instead of adding a second one.
    /// </summary>
    public Result SetProfileWithoutOwner(StoreProfile final, IReadOnlyCollection<LanguageCode> requiredLanguages, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(final);
        if (Owner is not null)
        {
            return StoreErrors.ProfileStoreHasOwner;
        }

        var revisionId = PendingProfileEdit?.Id;
        if (revisionId is null)
        {
            var submitted = SubmitProfileEdit(final, actorId, now);
            if (submitted.IsFailure)
            {
                return submitted.Error;
            }

            revisionId = submitted.Value;
        }

        return ApproveProfileEdit(revisionId.Value, final, requiredLanguages, actorId, now);
    }

    public Result RejectProfileEdit(Guid revisionId, string? reason, Guid reviewerId, DateTimeOffset now)
    {
        var pending = FindPending(revisionId);
        if (pending.IsFailure)
        {
            return pending.Error;
        }

        var decided = pending.Value.Approval.Reject(reviewerId, reason, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        pending.Value.Decide(decided.Value, final: null);
        Raise(new StoreProfileEditRejected(Id, revisionId, decided.Value.LastReview!.Reason!, reviewerId, now));
        return Result.Success();
    }
}
