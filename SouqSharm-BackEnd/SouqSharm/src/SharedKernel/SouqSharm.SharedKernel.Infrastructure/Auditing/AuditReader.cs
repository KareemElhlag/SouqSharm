using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary>
/// One audit row as the team reads it: who, when, what, on which entity, and the details with secrets masked again
/// (they are masked when written; this read masks a second time). IP address, user agent and trace id are not returned.
/// </summary>
public sealed record AuditEntryView(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorUserId,
    string ActorType,
    string Action,
    string? EntityType,
    string? EntityId,
    JsonNode? Details);

/// <param name="Action">An action or its prefix ("identity.staff" matches identity.staff.terminated).</param>
public sealed record AuditFilter(string? Action, string? EntityType, string? EntityId, Guid? ActorUserId, DateTimeOffset? From, DateTimeOffset? To);

/// <summary>GET /api/admin/audit (permission audit.read): newest first, paged, read only.</summary>
public sealed class AuditReader(AuditDbContext context)
{
    public const int MaxFilterLength = 100;

    public async Task<PagedList<AuditEntryView>> ListAsync(AuditFilter filter, PageRequest page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var entries = context.Entries.AsNoTracking();
        if (Cut(filter.Action) is { } action)
        {
            entries = entries.Where(e => e.Action.StartsWith(action));
        }

        if (Cut(filter.EntityType) is { } entityType)
        {
            entries = entries.Where(e => e.EntityType == entityType);
        }

        if (Cut(filter.EntityId) is { } entityId)
        {
            entries = entries.Where(e => e.EntityId == entityId);
        }

        if (filter.ActorUserId is { } actor)
        {
            entries = entries.Where(e => e.ActorUserId == actor);
        }

        if (filter.From is { } from)
        {
            entries = entries.Where(e => e.OccurredAtUtc >= from);
        }

        if (filter.To is { } to)
        {
            entries = entries.Where(e => e.OccurredAtUtc < to);
        }

        var rows = await entries
            .StableOrder(e => e.OccurredAtUtc, e => e.Id)
            .Select(e => new { e.Id, e.OccurredAtUtc, e.ActorUserId, e.ActorType, e.Action, e.EntityType, e.EntityId, e.Details })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(e => new AuditEntryView(e.Id, e.OccurredAtUtc, e.ActorUserId, e.ActorType, e.Action, e.EntityType, e.EntityId, SafeDetails(e.Details)));
    }

    /// <summary>The stored JSON with every value under a secret name masked and contact values partly hidden.</summary>
    public static JsonNode? SafeDetails(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
        {
            return null;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(details);
        }
        catch (JsonException)
        {
            return JsonValue.Create(SensitiveData.Redacted);
        }

        Mask(node, null);
        return node;
    }

    private static void Mask(JsonNode? node, string? name)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    if (obj[key] is JsonValue value && value.TryGetValue<string>(out var text))
                    {
                        obj[key] = SensitiveData.Protect(key, text);
                    }
                    else if (SensitiveData.IsSecret(key))
                    {
                        obj[key] = SensitiveData.Redacted;
                    }
                    else
                    {
                        Mask(obj[key], key);
                    }
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue value && value.TryGetValue<string>(out var text))
                    {
                        array[i] = SensitiveData.Protect(name, text);
                    }
                    else
                    {
                        Mask(array[i], name);
                    }
                }

                break;
        }
    }

    private static string? Cut(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length > MaxFilterLength ? text[..MaxFilterLength] : text;
    }
}
