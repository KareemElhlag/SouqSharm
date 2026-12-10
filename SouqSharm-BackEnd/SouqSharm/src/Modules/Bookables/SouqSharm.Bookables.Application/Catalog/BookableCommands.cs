using System.Text.Json;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Application.Catalog;

// Merchant commands (/api/merchant/{kind}/...): Kind is the route segment (activities, courses, services); MerchantId is
// the signed-in account and the store comes from its link. Every change the customer sees goes back to Pending.

/// <summary>
/// Creates an item (Pending). Texts in <paramref name="SourceLanguage"/>; price in the store currency;
/// <paramref name="DetailsJson"/> is the kind's details (see docs/plans/activities-courses-services.md, section 4).
/// </summary>
public sealed record CreateBookableCommand(
    Guid MerchantId,
    string Kind,
    Guid CategoryId,
    string SourceLanguage,
    string Name,
    string? Description,
    IReadOnlyList<string>? Highlights,
    decimal Price,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    decimal? Latitude,
    decimal? Longitude,
    string? AreaCode,
    string? DetailsJson) : ICommand<Guid>;

public sealed record UpdateBookableCommand(
    Guid MerchantId,
    string Kind,
    Guid BookableId,
    Guid CategoryId,
    string Name,
    string? Description,
    IReadOnlyList<string>? Highlights,
    decimal Price,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    decimal? Latitude,
    decimal? Longitude,
    string? AreaCode) : ICommand;

/// <summary>Replaces the details (texts in the item's source language).</summary>
public sealed record ChangeBookableDetailsCommand(Guid MerchantId, string Kind, Guid BookableId, string? DetailsJson) : ICommand;

/// <summary><paramref name="MediaKind"/>: "image" or "panorama360" (needs the store's 360 flag). The upload's purpose is "bookable-media".</summary>
public sealed record AddBookableMediaCommand(Guid MerchantId, string Kind, Guid BookableId, string FileKey, string? MediaKind, int SortOrder) : ICommand;

public sealed record RemoveBookableMediaCommand(Guid MerchantId, string Kind, Guid BookableId, string FileKey) : ICommand;

public sealed record ArchiveBookableCommand(Guid MerchantId, string Kind, Guid BookableId) : ICommand;

public sealed record UnarchiveBookableCommand(Guid MerchantId, string Kind, Guid BookableId) : ICommand;

public sealed record GetMyBookableQuery(Guid MerchantId, string Kind, Guid BookableId) : IQuery<BookableResponse>;

public sealed record ListMyBookablesQuery(Guid MerchantId, string Kind, string? State, int Page = 1, int PageSize = 20) : IQuery<PagedList<BookableListItem>>;

// Team (/api/admin/bookables/...). ExpectedVersion is the version the reviewer looked at: a merchant edit in between
// answers 409 instead of approving content nobody reviewed.

public sealed record ListPendingBookablesQuery(string? Kind, int Page = 1, int PageSize = 20) : IQuery<PagedList<BookableListItem>>;

/// <summary>GET api/admin/bookables: every activity, course and service, any state ("Pending", "Approved", "Rejected", "Archived").</summary>
public sealed record ListAllBookablesQuery(string? Kind, string? State, Guid? StoreId, string? Search, int Page = 1, int PageSize = 20) : IQuery<PagedList<BookableListItem>>;

public sealed record GetBookableQuery(Guid BookableId) : IQuery<BookableResponse>;

/// <summary>Texts in every offered language; <paramref name="DetailsJson"/> the details with their texts completed (null = unchanged).</summary>
public sealed record ApproveBookableCommand(
    Guid BookableId,
    uint ExpectedVersion,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string>? Descriptions,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? Highlights,
    string? DetailsJson,
    Guid ActorId) : ICommand;

public sealed record RejectBookableCommand(Guid BookableId, uint ExpectedVersion, string Reason, Guid ActorId) : ICommand;

/// <summary>The full item for its merchant and the team.</summary>
public sealed record BookableResponse(
    Guid Id,
    Guid StoreId,
    string Kind,
    Guid CategoryId,
    string SourceLanguage,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string>? Description,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Highlights,
    decimal Price,
    string Currency,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    LocationResponse? Location,
    JsonElement Details,
    int DetailsVersion,
    IReadOnlyList<BookableMediaResponse> Media,
    string ApprovalState,
    string? RejectionReason,
    bool IsArchived,
    uint Version);

public sealed record LocationResponse(decimal Latitude, decimal Longitude, string? AreaCode);

/// <param name="Url">Signed read link (expires).</param>
public sealed record BookableMediaResponse(string FileKey, string Kind, int SortOrder, string? Url = null);
