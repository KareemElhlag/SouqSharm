using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedServices.Notifications.Development;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>Rate limits out of the way, so the tests see the races and not the limiter.</summary>
public sealed class ConcurrencyApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:PermitLimit", "100000"),
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Platform:RateLimiting:RegistrationPermitLimit", "100000"),
        ("Identity:Otp:MaxFailedVerificationsPerDay", "100"),
    ];
}

/// <summary>
/// Review C2, M3, M4 and the parallel OTP guesses, end to end on PostgreSQL: every scenario fires 20 requests at once.
/// Guide: docs/build/12-concurrency-and-transactions.md.
/// </summary>
public sealed partial class ConcurrencyApiTests(ConcurrencyApiFactory factory) : IClassFixture<ConcurrencyApiFactory>
{
    private const int Parallel = 20;
    private const string Password = "Sharm-Sun-2026!";
    private static int _counter = 9000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DevelopmentMessageLog MessageLog => factory.Services.GetRequiredService<DevelopmentMessageLog>();

    [Fact]
    public async Task ParallelWrongPasswords_LockTheAccountExactlyOnce()
    {
        var email = await RegisterAsync();

        var statuses = await AllAtOnceAsync(_ => LoginAsync(email, "Wrong-Pass-123"));

        // Every request got a normal answer (never 409/500/503), the lockout happened once and holds.
        Assert.All(statuses, s => Assert.Contains(s, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden }));
        Assert.Equal(1, await AuditCountAsync("identity.login.locked_out", email));
        Assert.Equal(User.MaxFailedLoginAttempts - 1, await AuditCountAsync("identity.login.failed", email));
        var user = await UserAsync(email);
        Assert.NotNull(user.LockoutEndUtc);

        using var right = await PostAsync("/api/identity/auth/login", new { identifier = email, password = Password, clientType = "mobile" });
        Assert.Equal(HttpStatusCode.Forbidden, right.StatusCode);
        Assert.Contains("ID.User.LockedOut", await right.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CorrectPassword_RacingALockout_NeverUndoesIt()
    {
        var email = await RegisterAsync();
        for (var i = 0; i < User.MaxFailedLoginAttempts - 1; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(email, "Wrong-Pass-123"));
        }

        // 19 wrong + 1 right at the same moment. The right one may win only if it commits before any wrong one (then the
        // 19 wrong ones lock the account again); it can never reset a lockout that a parallel request already committed.
        var statuses = await AllAtOnceAsync(i => LoginAsync(email, i == 0 ? Password : "Wrong-Pass-123"));

        Assert.Contains(statuses[0], new[] { HttpStatusCode.OK, HttpStatusCode.Forbidden });
        Assert.All(statuses.Skip(1), s => Assert.Contains(s, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden }));
        Assert.Equal(1, await AuditCountAsync("identity.login.locked_out", email));
        Assert.NotNull((await UserAsync(email)).LockoutEndUtc);
    }

    [Fact]
    public async Task ParallelCodeRequests_IssueOneCode()
    {
        // M4: cooldown/caps and the insert run under one advisory lock per destination.
        var email = await RegisterAsync();

        var statuses = await AllAtOnceAsync(_ => StatusAsync(PostAsync("/api/identity/password/forgot", new { identifier = email })));

        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.Accepted, s));
        Assert.Single(await CodesAsync(email, OtpPurpose.PasswordReset));
        await Task.Delay(500, Ct);
        Assert.Single(ResetMessages(email));
    }

    [Fact]
    public async Task ParallelWrongGuesses_AreAllCounted_AndKillTheCode()
    {
        var email = await RegisterAsync();
        var code = await RequestResetCodeAsync(email);

        var statuses = await AllAtOnceAsync(i => StatusAsync(ResetAsync(email, Wrong(code, i), "Coral-Reef-Sharm-01")));

        // Guesses run one at a time per account: exactly MaxAttempts are counted, then the code is dead for everyone.
        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.BadRequest, s));
        var issued = Assert.Single(await CodesAsync(email, OtpPurpose.PasswordReset));
        Assert.Equal(5, issued.FailedAttempts);
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(ResetAsync(email, code, "Coral-Reef-Sharm-02")));
    }

    [Fact]
    public async Task ParallelResets_WithOneCode_OneWins()
    {
        // M3: code check, new password and session ends commit together; one code changes the password once.
        var email = await RegisterAsync();
        var code = await RequestResetCodeAsync(email);

        var statuses = await AllAtOnceAsync(i => StatusAsync(ResetAsync(email, code, NewPassword(i))));

        var winner = Array.IndexOf(statuses, HttpStatusCode.NoContent);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.NoContent));
        Assert.Equal(Parallel - 1, statuses.Count(s => s == HttpStatusCode.BadRequest));
        Assert.NotNull(Assert.Single(await CodesAsync(email, OtpPurpose.PasswordReset)).ConsumedAtUtc);
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(email, NewPassword(winner)));
    }

    [Fact]
    public async Task ResetThatFails_AfterTheCodeCheck_DoesNotBurnTheCode()
    {
        // M3: force the password update to fail after the code was accepted; nothing of it may stay committed.
        var email = await RegisterAsync();
        var code = await RequestResetCodeAsync(email);
        var userId = (await UserAsync(email)).Id.Value;
        var trigger = "fail_reset_" + Guid.NewGuid().ToString("N")[..12];
        await SqlAsync($"""
            CREATE FUNCTION identity.{trigger}() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'forced failure for the test'; END $$;
            CREATE TRIGGER {trigger} BEFORE UPDATE OF password_hash ON identity.users
            FOR EACH ROW WHEN (OLD.id = '{userId}') EXECUTE FUNCTION identity.{trigger}();
            """);
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, await StatusAsync(ResetAsync(email, code, NewPassword(1))));
            var stillUsable = Assert.Single(await CodesAsync(email, OtpPurpose.PasswordReset));
            Assert.Null(stillUsable.ConsumedAtUtc);
            Assert.Equal(0, stillUsable.FailedAttempts);
        }
        finally
        {
            await SqlAsync($"DROP TRIGGER {trigger} ON identity.users; DROP FUNCTION identity.{trigger}();");
        }

        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(ResetAsync(email, code, NewPassword(1))));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(email, NewPassword(1)));
    }

    [Fact]
    public async Task ParallelEnds_OfOneSession_AllSucceed_AuditedOnce()
    {
        var email = await RegisterAsync();
        var (_, keeper) = await SignInAsync(email);
        var (target, _) = await SignInAsync(email);

        var statuses = await AllAtOnceAsync(_ => StatusAsync(SendAsync(HttpMethod.Delete, $"/api/identity/sessions/{target}", keeper)));

        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.NoContent, s));
        await using var scope = factory.Services.CreateAsyncScope();
        var audits = await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Entries.AsNoTracking()
            .CountAsync(e => e.Action == "identity.session.revoked" && e.EntityId == target.ToString(), Ct);
        Assert.Equal(1, audits);
    }

    [Fact]
    public async Task ParallelMarkRead_OfOneNotification_AllSucceed()
    {
        var email = await RegisterAsync();
        var (_, token) = await SignInAsync(email);
        using (var change = await SendAsync(HttpMethod.Post, "/api/identity/password/change", token, new { currentPassword = Password, newPassword = NewPassword(3) }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        // The password-changed notice arrives through the domain-event outbox worker (ADR-0014): poll for it.
        Guid id = default;
        for (var i = 0; i < 100 && id == default; i++)
        {
            using var list = await SendAsync(HttpMethod.Get, "/api/notifications", token);
            var items = (await list.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items");
            if (items.GetArrayLength() > 0)
            {
                id = items[0].GetProperty("id").GetGuid();
            }
            else
            {
                await Task.Delay(100, Ct);
            }
        }

        Assert.NotEqual(default, id);

        var statuses = await AllAtOnceAsync(_ => StatusAsync(SendAsync(HttpMethod.Post, $"/api/notifications/{id}/read", token)));

        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.NoContent, s));
    }

    /// <summary>Starts <see cref="Parallel"/> requests and releases them at the same moment.</summary>
    private static async Task<T[]> AllAtOnceAsync<T>(Func<int, Task<T>> request)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(i => Task.Run(
            async () =>
            {
                await start.Task;
                return await request(i);
            },
            Ct)).ToArray();
        start.SetResult();
        return await Task.WhenAll(tasks);
    }

    private async Task<HttpStatusCode> LoginAsync(string email, string password) =>
        await StatusAsync(PostAsync("/api/identity/auth/login", new { identifier = email, password, clientType = "mobile" }));

    private async Task<(Guid SessionId, string AccessToken)> SignInAsync(string email)
    {
        using var login = await PostAsync("/api/identity/auth/login", new { identifier = email, password = Password, clientType = "mobile" });
        var body = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.True(login.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return (body.GetProperty("sessionId").GetGuid(), body.GetProperty("accessToken").GetString()!);
    }

    private async Task<string> RequestResetCodeAsync(string email)
    {
        using (var forgot = await PostAsync("/api/identity/password/forgot", new { identifier = email }))
        {
            Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        }

        for (var i = 0; i < 50; i++)
        {
            if (ResetMessages(email) is [var message, ..])
            {
                return SixDigits().Match(message.Text).Value;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException($"No reset code for {email}.");
    }

    private Task<HttpResponseMessage> ResetAsync(string email, string code, string newPassword) =>
        PostAsync("/api/identity/password/reset", new { identifier = email, code, newPassword });

    private List<SentMessage> ResetMessages(string email) =>
        MessageLog.For(email).Where(m => m.Subject?.Contains("إعادة تعيين", StringComparison.Ordinal) == true).ToList();

    private async Task<List<OneTimeCode>> CodesAsync(string email, OtpPurpose purpose)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var destination = email.ToLowerInvariant();
        return await scope.ServiceProvider.GetRequiredService<AccountsDbContext>().OneTimeCodes.AsNoTracking()
            .Where(c => c.Destination == destination && c.Purpose == purpose)
            .ToListAsync(Ct);
    }

    private async Task<User> UserAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        var destination = email.ToLowerInvariant();
        var userId = await db.OneTimeCodes.AsNoTracking().Where(c => c.Destination == destination).Select(c => c.UserId).FirstAsync(Ct);
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, Ct);
    }

    private async Task<int> AuditCountAsync(string action, string email)
    {
        // By account id (entity id of the sign-in audit rows); the hidden identifier is the same for every test account.
        var userId = (await UserAsync(email)).Id.Value.ToString();
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Entries.AsNoTracking()
            .CountAsync(e => e.Action == action && e.EntityId == userId, Ct);
    }

    private async Task SqlAsync(string sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountsDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
    }

    private async Task<string> RegisterAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        var email = $"race{n}.{Guid.NewGuid():N}@example.com";
        var national = $"10{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}";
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

    private static async Task<HttpStatusCode> StatusAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        return response.StatusCode;
    }

    private Task<HttpResponseMessage> PostAsync(string url, object body) => SendAsync(HttpMethod.Post, url, null, body);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? bearer, object? body = null)
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        using var request = new HttpRequestMessage(method, url);
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Ct);
    }

    private static string NewPassword(int i) => $"Coral-Reef-{i:D2}-Sharm";

    private static string Wrong(string code, int salt) =>
        ((int.Parse(code, System.Globalization.CultureInfo.InvariantCulture) + 1 + salt) % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex SixDigits();
}
