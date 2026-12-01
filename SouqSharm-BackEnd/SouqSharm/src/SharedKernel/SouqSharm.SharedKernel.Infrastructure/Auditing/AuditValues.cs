using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary>Who/where/trace for an audit row, and masking of the values written.</summary>
internal static class AuditValues
{
    public static string? Text(object? value) => value switch
    {
        null => null,
        string s => s,
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    public static string? Json(IReadOnlyDictionary<string, string?>? details) =>
        details is null || details.Count == 0
            ? null
            : JsonSerializer.Serialize(details.ToDictionary(d => d.Key, d => SensitiveData.Protect(d.Key, d.Value)));

    public static AuditEntry Entry(
        IServiceProvider services,
        DateTimeOffset now,
        string action,
        string? entityType,
        string? entityId,
        string? details,
        Guid? actorUserId = null)
    {
        var user = services.GetService<ICurrentUser>();
        var request = services.GetService<IRequestContext>();
        var signedIn = user?.IsAuthenticated == true && user.UserId is not null;
        return AuditEntry.Create(
            now,
            action,
            entityType,
            entityId,
            details,
            actorUserId ?? (signedIn ? user!.UserId : null),
            signedIn || actorUserId is not null,
            Activity.Current?.TraceId.ToString(),
            request?.IpAddress,
            request?.UserAgent);
    }
}
