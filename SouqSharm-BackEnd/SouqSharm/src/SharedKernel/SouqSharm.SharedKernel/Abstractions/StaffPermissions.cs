namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// What a staff (internal team) account may do on <c>/api/admin</c>. One list for every module;
/// endpoints use <c>[RequirePermission(StaffPermissions.X)]</c>.
/// </summary>
public static class StaffPermissions
{
    public const string UsersManage = "users.manage";
    public const string StaffManage = "staff.manage";
    public const string CatalogManage = "catalog.manage";
    public const string StoresManage = "stores.manage";
    public const string Moderation = "moderation";
    public const string StockManage = "stock.manage";
    public const string OrdersManage = "orders.manage";
    public const string SettingsManage = "settings.manage";

    /// <summary>Read the audit trail (GET /api/admin/audit). Separate from every manage permission.</summary>
    public const string AuditRead = "audit.read";

    public static IReadOnlyList<string> All { get; } =
    [
        UsersManage, StaffManage, CatalogManage, StoresManage, Moderation, StockManage, OrdersManage, SettingsManage, AuditRead,
    ];

    public static bool IsKnown(string? permission) => permission is not null && All.Contains(permission, StringComparer.Ordinal);
}
