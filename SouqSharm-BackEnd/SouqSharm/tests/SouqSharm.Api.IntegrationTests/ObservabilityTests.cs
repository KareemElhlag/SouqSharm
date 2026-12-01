using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;
using Serilog.Parsing;
using SouqSharm.Api.Shared.Observability;
using SouqSharm.SharedKernel.Infrastructure.Auditing;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>Audit trail of sign-ins and log masking (docs/build/11-observability-and-audit.md).</summary>
public sealed class ObservabilityTests(AuthApiFactory factory) : IClassFixture<AuthApiFactory>
{
    private const string Password = "Sharm-Sun-2026!";
    private static int _counter = 3000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SignIns_AreAudited_WithTheIdentifierPartlyHidden_AndNoPassword()
    {
        var email = await RegisterAsync();

        using (var wrong = await PostAsync("/api/identity/auth/login", new { identifier = email, password = "Wrong-Pass-123", clientType = "mobile" }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        using (var right = await PostAsync("/api/identity/auth/login", new { identifier = email, password = Password, clientType = "mobile" }))
        {
            Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var masked = email[..2] + "***" + email[email.IndexOf('@', StringComparison.Ordinal)..];
        // Details is jsonb, so the text match runs in memory.
        var rows = (await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Entries.AsNoTracking()
                .Where(e => e.Action.StartsWith("identity.login."))
                .ToListAsync(Ct))
            .Where(e => e.Details is not null && e.Details.Contains(masked, StringComparison.Ordinal))
            .ToList();

        Assert.Contains(rows, r => r.Action == "identity.login.failed" && r.ActorUserId != null);
        Assert.Contains(rows, r => r.Action == "identity.login.succeeded");
        Assert.All(rows, r =>
        {
            Assert.DoesNotContain(email, r.Details!, StringComparison.Ordinal);
            Assert.DoesNotContain(Password, r.Details!, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void LogEvents_HideSecretsAndContactData()
    {
        var properties = new[]
        {
            new LogEventProperty("Password", new ScalarValue("Sharm-Sun-2026!")),
            new LogEventProperty("RefreshToken", new ScalarValue("abc.def")),
            new LogEventProperty("Email", new ScalarValue("mona.hassan@example.com")),
            new LogEventProperty("Path", new ScalarValue("/api/identity/auth/login")),
            new LogEventProperty("Command", new StructureValue(
            [
                new LogEventProperty("Identifier", new ScalarValue("0123456789")),
                new LogEventProperty("NewPassword", new ScalarValue("Sharm-Sun-2026!")),
                new LogEventProperty("ClientType", new ScalarValue("mobile")),
            ], "LoginCommand")),
        };
        var logEvent = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, new MessageTemplateParser().Parse("x"), properties);

        new SensitiveDataEnricher().Enrich(logEvent, null!);

        Assert.Equal("\"***\"", logEvent.Properties["Password"].ToString());
        Assert.Equal("\"***\"", logEvent.Properties["RefreshToken"].ToString());
        Assert.Equal("\"mo***@example.com\"", logEvent.Properties["Email"].ToString());
        Assert.Equal("\"/api/identity/auth/login\"", logEvent.Properties["Path"].ToString());
        var command = logEvent.Properties["Command"].ToString();
        Assert.DoesNotContain("Sharm-Sun-2026!", command, StringComparison.Ordinal);
        Assert.DoesNotContain("0123456789", command, StringComparison.Ordinal);
        Assert.Contains("ClientType: \"mobile\"", command, StringComparison.Ordinal);
    }

    private async Task<string> RegisterAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        var email = $"obs{n}.{Guid.NewGuid():N}@example.com";
        var national = $"15{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}";
        using var register = await PostAsync("/api/identity/register/individual", new
        {
            email,
            phone = "0" + national,
            password = Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        return email;
    }

    private async Task<HttpResponseMessage> PostAsync(string url, object body)
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        return await client.PostAsJsonAsync(url, body, Ct);
    }
}
