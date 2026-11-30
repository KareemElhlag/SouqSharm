using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Templates;

/// <summary>One message in every language, and the channels it goes to by default.</summary>
public sealed record NotificationTemplate(
    string Key,
    IReadOnlyList<NotificationChannel> Channels,
    IReadOnlyDictionary<LanguageCode, string> Titles,
    IReadOnlyDictionary<LanguageCode, string> Bodies,
    IReadOnlySet<string> Parameters);

/// <summary>A template rendered for one language.</summary>
public sealed record RenderedMessage(string Title, string Body);
