using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Domain.Stores;

/// <summary>Store: settings (team), photos and the private helpers.</summary>
public sealed partial class Store
{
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

        // A new or removed written address must be checked again before it is public.
        if (!string.Equals(location?.Address, Location?.Address, StringComparison.Ordinal))
        {
            AddressPublished = false;
        }

        Location = location;
        return Result.Success();
    }

    /// <summary>Staff decision: show the written address on the public store page, or hide it.</summary>
    public Result SetAddressPublished(bool published, Guid actorId, DateTimeOffset now)
    {
        if (Status == StoreStatus.Closed)
        {
            return StoreErrors.StoreClosed;
        }

        if (published && Location?.Address is null)
        {
            return StoreErrors.AddressMissing;
        }

        if (AddressPublished != published)
        {
            AddressPublished = published;
            Raise(new StoreAddressVisibilityChanged(Id, published, actorId, now));
        }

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
