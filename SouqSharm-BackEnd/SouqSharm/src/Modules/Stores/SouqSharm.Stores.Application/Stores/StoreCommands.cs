using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Stores.Application.Stores;

// Team commands (POST/PUT /api/admin/stores/...). ActorId is the signed-in staff member, never taken from the body.

/// <summary>Creates a Draft store. The name/description are in <paramref name="SourceLanguage"/> and wait for approval.</summary>
public sealed record CreateStoreCommand(
    Guid CategoryId,
    string CurrencyCode,
    string SourceLanguage,
    string Name,
    string? Description,
    Guid ActorId) : ICommand<CreateStoreResponse>;

public sealed record CreateStoreResponse(Guid StoreId, string StoreNumber);

/// <summary>Links a merchant account to the store (one merchant, one store).</summary>
public sealed record LinkStoreOwnerCommand(Guid StoreId, Guid UserId, Guid ActorId) : ICommand;

public sealed record UnlinkStoreOwnerCommand(Guid StoreId, Guid ActorId) : ICommand;

public sealed record TransferStoreOwnerCommand(Guid StoreId, Guid NewUserId, Guid ActorId) : ICommand;

public sealed record ActivateStoreCommand(Guid StoreId, Guid ActorId) : ICommand;

public sealed record SuspendStoreCommand(Guid StoreId, string Reason, Guid ActorId) : ICommand;

public sealed record RestoreStoreCommand(Guid StoreId, string? Note, Guid ActorId) : ICommand;

public sealed record CloseStoreCommand(Guid StoreId, string Reason, Guid ActorId) : ICommand;

/// <summary>Suspends the store and its owner's account together (decision 3): both change or neither does.</summary>
public sealed record SuspendStoreAndOwnerCommand(Guid StoreId, string Reason, Guid ActorId) : ICommand;

/// <summary>Restores the store and reactivates its owner's account together.</summary>
public sealed record RestoreStoreAndOwnerCommand(Guid StoreId, string? Note, Guid ActorId) : ICommand;

public sealed record ChangeStoreCapabilitiesCommand(Guid StoreId, int Capabilities, Guid ActorId) : ICommand;

public sealed record SetStore360MediaCommand(Guid StoreId, bool Allowed) : ICommand;

/// <summary>Merchant (PUT /api/merchant/store/profile): the store comes from the link, the language from the account.</summary>
public sealed record SubmitStoreProfileCommand(Guid MerchantId, string SourceLanguage, string Name, string? Description) : ICommand<Guid>;

/// <summary>Team approval: the texts in every language (iso code → text), the revision the team looked at.</summary>
/// <summary>
/// PUT /api/admin/stores/{id}/profile: staff set the profile of a store with no owner, in every offered language
/// (iso code → text). Applied at once as an approved revision; refused when the store has an owner.
/// </summary>
public sealed record SetStoreProfileCommand(
    Guid StoreId,
    string? SourceLanguage,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string>? Descriptions,
    Guid ActorId) : ICommand;

public sealed record ApproveStoreProfileCommand(
    Guid StoreId,
    Guid RevisionId,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string>? Descriptions,
    Guid ActorId) : ICommand;

public sealed record RejectStoreProfileCommand(Guid StoreId, Guid RevisionId, string Reason, Guid ActorId) : ICommand;

public sealed record GetStoreQuery(Guid StoreId) : IQuery<StoreDetailsResponse>;

/// <summary>GET /api/merchant/store: the merchant's own store.</summary>
public sealed record GetMyStoreQuery(Guid MerchantId) : IQuery<StoreDetailsResponse>;

public sealed record StoreDetailsResponse(
    Guid Id,
    string StoreNumber,
    Guid CategoryId,
    string Status,
    int Capabilities,
    string Currency,
    bool Allows360Media,
    Guid? OwnerUserId,
    IReadOnlyDictionary<string, string>? Name,
    IReadOnlyDictionary<string, string>? Description,
    Guid? PendingRevisionId,
    IReadOnlyList<StoreStatusEntry> StatusHistory,
    IReadOnlyList<StoreMediaEntry> Media,
    StoreLocationView? Location = null,
    bool AddressPublished = false,
    StoreContactView? DirectContact = null);

/// <summary>Where the store is, as the team and the owner see it (the written address even while it is not published).</summary>
public sealed record StoreLocationView(double Latitude, double Longitude, string? Address);

public sealed record StoreContactView(string Phone, string Address);

/// <summary>A store photo with its review state (Pending, Approved, Rejected) for the merchant and the team.</summary>
/// <param name="Url">Signed read link (expires; ask again for a fresh one).</param>
public sealed record StoreMediaEntry(Guid Id, string FileKey, string Kind, string Role, int SortOrder, string State, string? RejectionReason, string? Url);

public sealed record StoreStatusEntry(string From, string To, string? Reason, Guid ActorId, DateTimeOffset AtUtc);

/// <summary>
/// POST /api/merchant/store/media. Kind: "image" or "panorama360"; Role: "logo", "cover" or "gallery".
/// The photo waits for the team's approval; returns its id.
/// </summary>
public sealed record AddStoreMediaCommand(Guid MerchantId, string FileKey, string? Kind, string? Role, int SortOrder) : ICommand<Guid>;

/// <summary>Merchant changes a photo (file, kind, order). An approved photo goes back to Pending.</summary>
public sealed record UpdateStoreMediaCommand(Guid MerchantId, Guid MediaId, string FileKey, string? Kind, int SortOrder) : ICommand;

public sealed record ApproveStoreMediaCommand(Guid StoreId, Guid MediaId, Guid ActorId) : ICommand;

public sealed record RejectStoreMediaCommand(Guid StoreId, Guid MediaId, string Reason, Guid ActorId) : ICommand;

public sealed record RemoveStoreMediaCommand(Guid MerchantId, Guid MediaId) : ICommand;
