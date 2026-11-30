using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;

/// <summary>
/// One item in a user's in-app notification center. Title and body are rendered in the user's language when the
/// notification is created (the inbox shows what was said, even if templates change later).
/// </summary>
public sealed class Notification : AggregateRoot<Guid>
{
    public const int MaxTemplateKeyLength = 100;
    public const int MaxTitleLength = 200;
    public const int MaxBodyLength = 2000;

    private Notification(Guid id, Guid userId, string templateKey, string title, string body, string? data, DateTimeOffset createdAtUtc)
        : base(id)
    {
        UserId = userId;
        TemplateKey = templateKey;
        Title = title;
        Body = body;
        Data = data;
        CreatedAtUtc = createdAtUtc;
    }

    private Notification()
    {
        TemplateKey = null!;
        Title = null!;
        Body = null!;
    }

    /// <summary>The only user who may see or change this notification.</summary>
    public Guid UserId { get; private set; }

    public string TemplateKey { get; private set; }

    public string Title { get; private set; }

    public string Body { get; private set; }

    /// <summary>Optional JSON for the client (e.g. a link or the id of an order).</summary>
    public string? Data { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ReadAtUtc { get; private set; }

    public bool IsRead => ReadAtUtc is not null;

    public static Notification Create(Guid userId, string templateKey, string title, string body, string? data, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A notification needs its owner.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(templateKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);

        return new Notification(
            Guid.CreateVersion7(now),
            userId,
            templateKey,
            Truncate(title.Trim(), MaxTitleLength),
            Truncate(body.Trim(), MaxBodyLength),
            string.IsNullOrWhiteSpace(data) ? null : data,
            now);
    }

    /// <summary>Marks it read once; reading it again changes nothing (the first read time is kept).</summary>
    public bool MarkRead(DateTimeOffset now)
    {
        if (ReadAtUtc is not null)
        {
            return false;
        }

        ReadAtUtc = now;
        return true;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
