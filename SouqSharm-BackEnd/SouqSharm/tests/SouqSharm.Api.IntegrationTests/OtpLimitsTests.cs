using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedServices.Notifications.Development;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>Small limits so the 24-hour caps can be reached in a test: no cooldown, 3 codes a day, 6 wrong guesses a day.</summary>
public sealed class OtpLimitsApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Identity:Otp:ResendCooldownSeconds", "0"),
        ("Identity:Otp:MaxCodesPerHour", "100"),
        ("Identity:Otp:MaxCodesPerDay", "3"),
        ("Identity:Otp:MaxFailedVerificationsPerDay", "6"),
    ];
}

/// <summary>Review finding C4: the number of codes and of wrong guesses per account is capped per 24 hours.</summary>
public sealed partial class OtpLimitsTests(OtpLimitsApiFactory factory) : IClassFixture<OtpLimitsApiFactory>
{
    private const string Password = "Sharm-Sun-2026!";
    private const string NewPassword = "Red-Sea-Coral-77";
    private static int _counter = 7000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DevelopmentMessageLog MessageLog => factory.Services.GetRequiredService<DevelopmentMessageLog>();

    [Fact]
    public async Task Forgot_StopsSendingCodes_AfterTheDailyCap_StillAnswering202()
    {
        var email = await RegisterAsync();

        for (var i = 0; i < 4; i++)
        {
            using var forgot = await SendAsync("/api/identity/password/forgot", new { identifier = email });
            Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        }

        await WaitForResetCodesAsync(email, 3);
        await Task.Delay(500, Ct);
        Assert.Equal(3, ResetMessages(email).Count);
    }

    [Fact]
    public async Task AfterTheDailyGuessBudget_EvenTheRightCodeIsRefused()
    {
        var email = await RegisterAsync();

        using (await SendAsync("/api/identity/password/forgot", new { identifier = email }))
        {
        }

        var first = CodeIn((await WaitForResetCodesAsync(email, 1))[0].Text);
        for (var i = 0; i < 5; i++)
        {
            using var wrong = await ResetAsync(email, Wrong(first, i));
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }

        using (await SendAsync("/api/identity/password/forgot", new { identifier = email }))
        {
        }

        var second = CodeIn((await WaitForResetCodesAsync(email, 2))[0].Text);
        using (var sixth = await ResetAsync(email, Wrong(second)))
        {
            Assert.Equal(HttpStatusCode.BadRequest, sixth.StatusCode);
        }

        // Budget used up (6 wrong guesses): the right code gets the same "invalid" answer, and the password is unchanged.
        using var right = await ResetAsync(email, second);
        var body = (await right.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetRawText();
        Assert.Equal(HttpStatusCode.BadRequest, right.StatusCode);
        Assert.Contains("ID.Otp.Invalid", body, StringComparison.Ordinal);

        using var login = await SendAsync("/api/identity/auth/login", new { identifier = email, password = Password, clientType = "mobile" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    private Task<HttpResponseMessage> ResetAsync(string email, string code) =>
        SendAsync("/api/identity/password/reset", new { identifier = email, code, newPassword = NewPassword });

    private async Task<string> RegisterAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        var email = $"limits{n}.{Guid.NewGuid():N}@example.com";
        var national = $"11{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}";
        using var register = await SendAsync("/api/identity/register/individual", new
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

    private async Task<HttpResponseMessage> SendAsync(string url, object body)
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        return await client.PostAsJsonAsync(url, body, Ct);
    }

    private List<SentMessage> ResetMessages(string email) =>
        MessageLog.For(email).Where(m => m.Subject?.Contains("إعادة تعيين", StringComparison.Ordinal) == true).ToList();

    /// <summary>Newest first, once at least <paramref name="count"/> reset messages arrived (they are sent in the background).</summary>
    private async Task<List<SentMessage>> WaitForResetCodesAsync(string email, int count)
    {
        for (var i = 0; i < 50; i++)
        {
            var messages = ResetMessages(email);
            if (messages.Count >= count)
            {
                return messages;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException($"Expected {count} reset message(s) for {email}.");
    }

    private static string CodeIn(string text) => SixDigits().Match(text).Value;

    private static string Wrong(string code, int salt = 0) =>
        ((int.Parse(code, System.Globalization.CultureInfo.InvariantCulture) + 1 + salt) % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex SixDigits();
}
