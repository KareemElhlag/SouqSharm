using System.Text.Json.Nodes;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Integrations;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>v1 close-out: audit details read back safely; the outbox backs off and gives up.</summary>
public sealed class AuditAndIntegrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SafeDetails_MasksSecretsAgain_AndHidesContacts_InNestedValues()
    {
        var node = AuditReader.SafeDetails("""{"reason":"Left","refreshToken":"abc","code":"123456","email":"mona.hassan@example.com","old":{"passwordHash":"x","phone":"+201001234567"},"list":[{"apiKey":"k"}]}""")!;

        Assert.Equal("Left", node["reason"]!.GetValue<string>());
        Assert.Equal("***", node["refreshToken"]!.GetValue<string>());
        Assert.Equal("***", node["code"]!.GetValue<string>());
        Assert.DoesNotContain("mona.hassan", node["email"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("***", node["old"]!["passwordHash"]!.GetValue<string>());
        Assert.DoesNotContain("1234", node["old"]!["phone"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("***", node["list"]![0]!["apiKey"]!.GetValue<string>());
    }

    [Fact]
    public void SafeDetails_ThatIsNotJson_IsReplacedWhole()
    {
        Assert.Null(AuditReader.SafeDetails(null));
        Assert.Equal("***", AuditReader.SafeDetails("not json {")!.GetValue<string>());
    }

    [Fact]
    public void OutboxEntry_BacksOff_ThenStops_AfterTheLastAttempt()
    {
        var entry = new IntegrationOutboxEntry("erp", "stock.changed", "{}", Now);

        entry.Failed("GEN.Unexpected", Now);
        Assert.Equal(Now.AddMinutes(1), entry.NextAttemptAtUtc);
        entry.Failed("GEN.Unexpected", Now);
        Assert.Equal(Now.AddMinutes(2), entry.NextAttemptAtUtc);

        for (var i = entry.Attempts; i < IntegrationOutboxEntry.MaxAttempts; i++)
        {
            entry.Failed("GEN.Unexpected", Now);
        }

        Assert.Null(entry.NextAttemptAtUtc);
        Assert.Null(entry.SentAtUtc);
    }

    [Fact]
    public void InboxHash_IsStable_AndNotThePayload()
    {
        var hash = IntegrationInbox.Sha256("""{"sku":"A1"}""");
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, IntegrationInbox.Sha256("""{"sku":"A1"}"""));
        Assert.DoesNotContain("sku", hash, StringComparison.Ordinal);
    }
}
