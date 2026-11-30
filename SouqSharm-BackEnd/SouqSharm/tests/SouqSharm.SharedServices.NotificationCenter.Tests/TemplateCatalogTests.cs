using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Templates;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

public sealed class TemplateCatalogTests
{
    private const string Valid = """
        { "templates": { "T.Hello": {
            "channels": [ "InApp", "Email" ],
            "title": { "en": "Hi {name}", "ar": "أهلاً {name}", "ru": "Привет {name}" },
            "body":  { "en": "Order {order} is ready", "ar": "الطلب {order} جاهز", "ru": "Заказ {order} готов" } } } }
        """;

    [Fact]
    public void Valid_Loads_AndRendersInTheUsersLanguage()
    {
        var catalog = TemplateCatalog.Load([("t.notifications.json", Valid)]);

        Assert.True(catalog.TryGet("T.Hello", out var template));
        Assert.Equal([NotificationChannel.InApp, NotificationChannel.Email], template.Channels);
        var message = TemplateCatalog.Render(template, LanguageCode.Arabic, new Dictionary<string, string> { ["name"] = "منى", ["order"] = "42" });
        Assert.Equal("أهلاً منى", message.Title);
        Assert.Equal("الطلب 42 جاهز", message.Body);
    }

    [Fact]
    public void MissingParameter_IsAProgrammingError()
    {
        var catalog = TemplateCatalog.Load([("t.notifications.json", Valid)]);
        catalog.TryGet("T.Hello", out var template);

        Assert.Throws<InvalidOperationException>(() => TemplateCatalog.Render(template, LanguageCode.English, new Dictionary<string, string> { ["name"] = "x" }));
    }

    [Theory]
    [InlineData("""{ "templates": { "T.A": { "channels": ["InApp"], "title": { "en": "a", "ar": "a" }, "body": { "en": "b", "ar": "b", "ru": "b" } } } }""", "no ru")]
    [InlineData("""{ "templates": { "T.A": { "channels": ["InApp"], "title": { "en": "{x}", "ar": "a", "ru": "a" }, "body": { "en": "b", "ar": "b", "ru": "b" } } } }""", "parameters")]
    [InlineData("""{ "templates": { "T.A": { "channels": ["Fax"], "title": { "en": "a", "ar": "a", "ru": "a" }, "body": { "en": "b", "ar": "b", "ru": "b" } } } }""", "unsupported channel")]
    [InlineData("""{ "templates": { "T.A": { "channels": [], "title": { "en": "a", "ar": "a", "ru": "a" }, "body": { "en": "b", "ar": "b", "ru": "b" } } } }""", "at least one channel")]
    public void Broken_StopsStartup(string json, string expected)
    {
        var error = Assert.Throws<InvalidOperationException>(() => TemplateCatalog.Load([("bad.notifications.json", json)]));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateKeys_AcrossFiles_StopStartup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => TemplateCatalog.Load([("a.notifications.json", Valid), ("b.notifications.json", Valid)]));
        Assert.Contains("duplicate", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EmailLayout_EncodesText_AndIsRightToLeftForArabic()
    {
        var html = EmailLayout.Html(LanguageCode.Arabic, "<b>t</b>", "a & b");

        Assert.Contains("dir=\"rtl\"", html, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;t&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("a &amp; b", html, StringComparison.Ordinal);
    }
}
