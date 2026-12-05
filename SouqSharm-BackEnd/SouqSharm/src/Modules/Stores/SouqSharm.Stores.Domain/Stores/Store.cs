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
public sealed class Store : AggregateRoot<StoreId>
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
        Raise(new StoreOwnerUnlinked(Id, owner.UserId, actorId, now));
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

    // ---- Settings (team) -------------------------------------------------------------------------------------

    public Result ChangeCapabilities(StoreCapabilities capabilities, Guid actorId, DateTimeOffset now)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (!capabilities.IsValid())
        {
            return StoreErrors.CapabilitiesInvalid;
        }

        if (capabilities != Capabilities)
        {
            Capabilities = capabilities;
            Raise(new StoreCapabilitiesChanged(Id, capabilities, actorId, now));
        }

        return Result.Success();
    }

    /// <summary>Moves the store to another category. Keeps its capabilities; drops a contact the new category forbids.</summary>
    public Result ChangeCategory(StoreCategory category, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(category);
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (category.Id == CategoryId)
        {
            return Result.Success();
        }

        CategoryId = category.Id;
        if (!category.AllowsDirectContact)
        {
            DirectContact = null;
        }

        Raise(new StoreCategoryChanged(Id, category.Id.Value, actorId, now));
        return Result.Success();
    }

    /// <summary>Sets or clears the direct contact. Only categories that allow it (police, hospitals…) may have one.</summary>
    public Result SetDirectContact(DirectContact? contact, StoreCategory category)
    {
        ArgumentNullException.ThrowIfNull(category);
        if (category.Id != CategoryId)
        {
            throw new ArgumentException("The category must be the store's own category.", nameof(category));
        }

        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (contact is not null && !category.AllowsDirectContact)
        {
            return StoreErrors.ContactNotAllowed;
        }

        DirectContact = contact;
        return Result.Success();
    }

    public Result SetLocation(StoreLocation? location)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        Location = location;
        return Result.Success();
    }

    public Result SetAllows360Media(bool allows)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        Allows360Media = allows;
        return Result.Success();
    }

    /// <summary>
    /// Adds a logo/cover/gallery photo; it waits for the team's approval. A 360° panorama needs
    /// <see cref="Allows360Media"/>. A new logo or cover replaces a logo/cover that is still waiting, while the
    /// approved one stays visible until the new one is approved.
    /// </summary>
    public Result<Guid> AddMedia(MediaItem item, StoreMediaRole role, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (item.Kind == MediaKind.Panorama360 && !Allows360Media)
        {
            return StoreErrors.Panorama360NotAllowed;
        }

        if (role != StoreMediaRole.Gallery)
        {
            _media.RemoveAll(m => m.Role == role && !m.Approval.IsApproved);
        }

        _media.RemoveAll(m => m.Item.FileKey == item.FileKey);
        if (_media.Count >= MaxMedia)
        {
            return StoreErrors.TooManyMedia(MaxMedia);
        }

        var media = new StoreMedia(item, role, now);
        _media.Add(media);
        return media.Id;
    }

    /// <summary>Changes a photo (file, kind or order). The change waits for approval again, even for an approved photo.</summary>
    public Result UpdateMedia(Guid mediaId, MediaItem item, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(item);
        var media = FindMedia(mediaId);
        if (media.IsFailure)
        {
            return media.Error;
        }

        if (item.Kind == MediaKind.Panorama360 && !Allows360Media)
        {
            return StoreErrors.Panorama360NotAllowed;
        }

        _media.RemoveAll(m => m.Id != mediaId && m.Item.FileKey == item.FileKey);
        media.Value.Replace(item, now);
        return Result.Success();
    }

    /// <summary>Team: approves a waiting photo. An approved logo/cover replaces the previous approved one.</summary>
    public Result ApproveMedia(Guid mediaId, Guid reviewerId, DateTimeOffset now)
    {
        var media = FindMedia(mediaId);
        if (media.IsFailure)
        {
            return media.Error;
        }

        var decided = media.Value.Approval.Approve(reviewerId, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        media.Value.Decide(decided.Value);
        if (media.Value.Role != StoreMediaRole.Gallery)
        {
            _media.RemoveAll(m => m.Id != mediaId && m.Role == media.Value.Role);
        }

        Raise(new StoreMediaApproved(Id, mediaId, reviewerId, now));
        return Result.Success();
    }

    /// <summary>Team: rejects a waiting photo with a reason. It stays hidden; the merchant can change or remove it.</summary>
    public Result RejectMedia(Guid mediaId, string? reason, Guid reviewerId, DateTimeOffset now)
    {
        var media = FindMedia(mediaId);
        if (media.IsFailure)
        {
            return media.Error;
        }

        var decided = media.Value.Approval.Reject(reviewerId, reason, now);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        media.Value.Decide(decided.Value);
        Raise(new StoreMediaRejected(Id, mediaId, decided.Value.LastReview!.Reason!, reviewerId, now));
        return Result.Success();
    }

    /// <summary>
    /// Changes the store currency. Refused once the store has listings, because their prices are in the old currency.
    /// The caller (application layer) answers <paramref name="hasListings"/> from the listings module.
    /// </summary>
    public Result ChangeCurrency(Currency currency, bool hasListings, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (currency == Currency)
        {
            return Result.Success();
        }

        if (hasListings)
        {
            return StoreErrors.CurrencyLockedByListings;
        }

        Currency = currency;
        Raise(new StoreCurrencyChanged(Id, currency.Code, actorId, now));
        return Result.Success();
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------

    private static string? CleanReason(string? reason)
    {
        var text = reason?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > MaxReasonLength ? null : text;
    }

    private Result Refuse(StoreStatus to) =>
        Status == StoreStatus.Closed ? StoreErrors.StoreClosed : StoreErrors.InvalidTransition(Status, to);

    private Result CheckReadyToGoLive()
    {
        if (Profile is null)
        {
            return StoreErrors.ProfileNotApproved;
        }

        return Owner is null ? StoreErrors.OwnerMissing : Result.Success();
    }

    private void ChangeStatus(StoreStatus to, string? reason, Guid actorId, DateTimeOffset now)
    {
        _statusHistory.Add(new StoreStatusChange(Status, to, reason, actorId, now));
        Status = to;
    }

    private ProfileRevision AddRevision(StoreProfile proposed, Guid submittedBy, DateTimeOffset now)
    {
        var revision = new ProfileRevision(proposed, submittedBy, now);
        _profileRevisions.Add(revision);
        Raise(new StoreProfileEditSubmitted(Id, revision.Id, submittedBy, now));
        return revision;
    }

    /// <summary>Removes a photo whatever its review state.</summary>
    public Result RemoveMedia(Guid mediaId)
    {
        var media = FindMedia(mediaId);
        if (media.IsFailure)
        {
            return media.Error;
        }

        _media.Remove(media.Value);
        return Result.Success();
    }

    private string BuildSearchText()
    {
        var names = Profile?.Name.Values.Values ?? [];
        var text = string.Join(' ', names.Prepend(Number.Value));
        return text.ToLowerInvariant();
    }

    private Result<StoreMedia> FindMedia(Guid mediaId)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        var media = _media.FirstOrDefault(m => m.Id == mediaId);
        return media is null ? StoreErrors.MediaNotFound : media;
    }

    private Result<ProfileRevision> FindPending(Guid revisionId)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        var pending = PendingProfileEdit;
        if (pending is null)
        {
            return StoreErrors.NoPendingEdit;
        }

        return pending.Id == revisionId ? pending : StoreErrors.StaleRevision;
    }
}
