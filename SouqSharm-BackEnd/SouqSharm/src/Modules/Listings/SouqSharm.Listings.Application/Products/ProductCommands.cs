using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Application.Products;

// Merchant commands (/api/merchant/products/...): MerchantId is the signed-in account; the store comes from its link.
// Every content change sends an approved product back to Pending and hides it until the team approves again.

/// <summary>Creates a product (Pending). Texts in <paramref name="SourceLanguage"/>; price in the store currency.</summary>
public sealed record CreateProductCommand(
    Guid MerchantId,
    Guid CategoryId,
    string SourceLanguage,
    string Name,
    string? Description,
    IReadOnlyList<string>? Features,
    decimal Price,
    string? Barcode,
    string? Sku,
    int InitialStock) : ICommand<Guid>;

/// <summary>Replaces the texts, category, price and codes. Texts are in the product's source language.</summary>
public sealed record UpdateProductCommand(
    Guid MerchantId,
    Guid ProductId,
    Guid CategoryId,
    string Name,
    string? Description,
    IReadOnlyList<string>? Features,
    decimal Price,
    string? Barcode,
    string? Sku) : ICommand;

public sealed record AddVariantCommand(Guid MerchantId, Guid ProductId, string? Color, string? Size, string? Sku, int InitialStock) : ICommand<Guid>;

public sealed record RemoveVariantCommand(Guid MerchantId, Guid ProductId, Guid VariantId) : ICommand;

/// <summary>Changes a variant's color, size or SKU (content: an approved product goes back to Pending). Stock stays.</summary>
public sealed record UpdateVariantCommand(Guid MerchantId, Guid ProductId, Guid VariantId, string? Color, string? Size, string? Sku) : ICommand;

public sealed record AddExtraCommand(Guid MerchantId, Guid ProductId, string Name, decimal Price) : ICommand<Guid>;

public sealed record UpdateExtraCommand(Guid MerchantId, Guid ProductId, Guid ExtraId, string Name, decimal Price, bool IsAvailable) : ICommand;

public sealed record RemoveExtraCommand(Guid MerchantId, Guid ProductId, Guid ExtraId) : ICommand;

/// <summary><paramref name="Kind"/>: "image" or "panorama360" (needs the store's 360 flag).</summary>
public sealed record AddProductMediaCommand(Guid MerchantId, Guid ProductId, string FileKey, string? Kind, int SortOrder) : ICommand;

public sealed record RemoveProductMediaCommand(Guid MerchantId, Guid ProductId, string FileKey) : ICommand;

public sealed record ArchiveProductCommand(Guid MerchantId, Guid ProductId) : ICommand;

/// <summary>Brings an archived product back; it waits for the team before it shows again.</summary>
public sealed record UnarchiveProductCommand(Guid MerchantId, Guid ProductId) : ICommand;

/// <summary>GET api/merchant/products/{id}/stock-movements: the stock log, newest first.</summary>
public sealed record ListStockMovementsQuery(Guid MerchantId, Guid ProductId, int Page = 1, int PageSize = 50) : IQuery<PagedList<StockMovementItem>>;

// Team commands (/api/admin/moderation/products/...). ExpectedVersion is the version the reviewer looked at:
// a merchant edit in between answers 409 instead of approving content nobody reviewed.

public sealed record ApproveProductCommand(
    Guid ProductId,
    uint ExpectedVersion,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string>? Descriptions,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? Features,
    Guid ActorId) : ICommand;

public sealed record RejectProductCommand(Guid ProductId, uint ExpectedVersion, string Reason, Guid ActorId) : ICommand;

// Queries

public sealed record GetProductQuery(Guid ProductId) : IQuery<ProductDetailsResponse>;

public sealed record GetMyProductQuery(Guid MerchantId, Guid ProductId) : IQuery<ProductDetailsResponse>;

public sealed record ListMyProductsQuery(Guid MerchantId, string? State, int Page = 1, int PageSize = 20) : IQuery<PagedList<ProductListItem>>;

public sealed record ListPendingProductsQuery(int Page = 1, int PageSize = 20) : IQuery<PagedList<ProductListItem>>;

/// <summary>GET api/admin/products: every product, any state ("Pending", "Approved", "Rejected", "Archived").</summary>
public sealed record ListAllProductsQuery(string? State, Guid? StoreId, Guid? CategoryId, string? Search, int Page = 1, int PageSize = 20) : IQuery<PagedList<ProductListItem>>;

public sealed record ProductDetailsResponse(
    Guid Id,
    Guid StoreId,
    Guid CategoryId,
    string SourceLanguage,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string>? Description,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Features,
    decimal Price,
    string Currency,
    string? Barcode,
    string? Sku,
    int TotalStock,
    IReadOnlyList<VariantResponse> Variants,
    IReadOnlyList<ExtraResponse> Extras,
    IReadOnlyList<MediaResponse> Media,
    string ApprovalState,
    string? RejectionReason,
    bool IsArchived,
    uint Version);

public sealed record VariantResponse(Guid Id, string? Color, string? Size, string? Sku, int Stock);

public sealed record ExtraResponse(Guid Id, IReadOnlyDictionary<string, string> Name, decimal Price, bool IsAvailable);

/// <param name="Url">Signed read link (expires).</param>
public sealed record MediaResponse(string FileKey, string Kind, int SortOrder, string? Url = null);
