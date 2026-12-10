using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedServices.Notifications.Development;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>Email/phone verification and forgot/reset/change password, end to end (docs/build/09-otp-and-passwords.md).</summary>
public sealed partial class OtpTests(AuthApiFactory factory) : IClassFixture<AuthApiFactory>
{
    private const string Password = "Sharm-Sun-2026!";
    private const string NewPassword = "Red-Sea-Coral-77";
    private static int _counter = 9000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ---------- Email / phone verification ----------

    [Fact]
    public async Task Registration_SendsTheEmailCodeAutomatically_AndConfirmingMarksTheEmailVerified()
    {
        var account = await RegisterAndLoginAsync();

        var message = await WaitForMessageAsync(account.Email, Verification);
        Assert.Equal("email", message.Channel);
        Assert.Contains("سوق شرم", message.Subject, StringComparison.Ordinal); // user's language (ar)
        var code = CodeIn(message.Text);

        using (var wrong = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/confirm", account.AccessToken, new { code = Wrong(code) }))
        {
            await AssertCodeAsync(wrong, HttpStatusCode.BadRequest, "ID.Otp.Invalid");
        }

        using (var right = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/confirm", account.AccessToken, new { code }))
        {
            Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
        }

        using var me = await SendAsync(HttpMethod.Get, "/api/identity/me", account.AccessToken);
        Assert.True((await Json(me)).GetProperty("emailConfirmed").GetBoolean());

        // The next tokens say so.
        using var refreshed = await SendAsync(HttpMethod.Post, "/api/identity/auth/refresh", null, new { refreshToken = account.RefreshToken });
        var payload = Payload((await Json(refreshed)).GetProperty("accessToken").GetString()!);
        Assert.True(payload.GetProperty("verified").GetBoolean());

        using var again = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/send", account.AccessToken);
        await AssertCodeAsync(again, HttpStatusCode.Conflict, "ID.Otp.AlreadyVerified");
    }

    [Fact]
    public async Task PhoneVerification_IsNotOfferedYet()
    {
        var account = await RegisterAndLoginAsync();

        using var send = await SendAsync(HttpMethod.Post, "/api/identity/verification/phone/send", account.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, send.StatusCode);
        Assert.Empty(MessageLog.For(account.E164));
    }

    [Fact]
    public async Task AskingAgain_RightAfterRegistration_Returns429_WithTheWait()
    {
        var account = await RegisterAndLoginAsync();
        await WaitForMessageAsync(account.Email, Verification);

        using var resend = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/send", account.AccessToken);

        await AssertCodeAsync(resend, HttpStatusCode.TooManyRequests, "ID.Otp.TooSoon");
        Assert.Single(MessageLog.For(account.Email));
    }

    [Fact]
    public async Task FiveWrongGuesses_KillTheCode_EvenForTheRightOneAfterwards()
    {
        var account = await RegisterAndLoginAsync();
        var code = CodeIn((await WaitForMessageAsync(account.Email, Verification)).Text);
        string last = string.Empty;
        for (var i = 0; i < 5; i++)
        {
            using var wrong = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/confirm", account.AccessToken, new { code = Wrong(code, i) });
            last = (await Json(wrong)).GetRawText();
        }

        using var right = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/confirm", account.AccessToken, new { code });

        Assert.Contains("ID.Otp.TooManyAttempts", last, StringComparison.Ordinal);
        await AssertCodeAsync(right, HttpStatusCode.BadRequest, "ID.Otp.Invalid");
    }

    [Fact]
    public async Task VerificationNeedsSigningIn()
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/send", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Forgot / reset ----------

    [Fact]
    public async Task Forgot_ForAnUnknownAccount_LooksExactlyTheSame_AndSendsNothing()
    {
        var account = await RegisterAndLoginAsync();
        var unknown = $"nobody{Next()}@example.com";

        using var known = await SendAsync(HttpMethod.Post, "/api/identity/password/forgot", null, new { identifier = account.Email });
        using var missing = await SendAsync(HttpMethod.Post, "/api/identity/password/forgot", null, new { identifier = unknown });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, missing.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(Ct), await missing.Content.ReadAsStringAsync(Ct));

        await WaitForMessageAsync(account.Email, PasswordReset);
        Assert.Empty(MessageLog.For(unknown));
    }

    [Fact]
    public async Task ResetByEmail_ChangesThePassword_EndsEverySession_AndVerifiesTheEmail()
    {
        var account = await RegisterAndLoginAsync();
        using (await SendAsync(HttpMethod.Post, "/api/identity/password/forgot", null, new { identifier = account.Email }))
        {
        }

        var code = CodeIn((await WaitForMessageAsync(account.Email, PasswordReset)).Text);

        using (var weak = await SendAsync(HttpMethod.Post, "/api/identity/password/reset", null, new { identifier = account.Email, code, newPassword = "password123" }))
        {
            await AssertCodeAsync(weak, HttpStatusCode.BadRequest, "ID.Password.TooCommon");
        }

        // The weak attempt did not burn the code.
        using (var reset = await SendAsync(HttpMethod.Post, "/api/identity/password/reset", null, new { identifier = account.Email, code, newPassword = NewPassword }))
        {
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        }

        using var oldSession = await SendAsync(HttpMethod.Get, "/api/identity/me", account.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);

        using var oldPassword = await LoginAsync(account.Email, Password);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);

        using var newLogin = await LoginAsync(account.Email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        Assert.True((await Json(newLogin)).GetProperty("user").GetProperty("isVerified").GetBoolean());

        // The code works once, and a "password changed" notice went out.
        using var replay = await SendAsync(HttpMethod.Post, "/api/identity/password/reset", null, new { identifier = account.Email, code, newPassword = "Another-Pass-99" });
        await AssertCodeAsync(replay, HttpStatusCode.BadRequest, "ID.Otp.Invalid");
        // The notice now travels via the domain-event outbox (ADR-0014), so wait for it like the codes.
        await WaitForMessageAsync(account.Email, m => m.Subject?.Contains("تغيير كلمة مرور", StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task ForgotWithThePhoneNumber_SendsTheCodeToTheAccountEmail_NotBySms()
    {
        var account = await RegisterAndLoginAsync();
        using (await SendAsync(HttpMethod.Post, "/api/identity/password/forgot", null, new { identifier = account.LocalPhone }))
        {
        }

        var email = await WaitForMessageAsync(account.Email, PasswordReset);
        Assert.Empty(MessageLog.For(account.E164));

        using var reset = await SendAsync(HttpMethod.Post, "/api/identity/password/reset", null, new { identifier = account.LocalPhone, code = CodeIn(email.Text), newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        using var login = await LoginAsync(account.E164, NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task ResetForAnUnknownAccount_GetsTheWrongCodeAnswer()
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/identity/password/reset", null, new { identifier = $"ghost{Next()}@example.com", code = "123456", newPassword = NewPassword });

        await AssertCodeAsync(response, HttpStatusCode.BadRequest, "ID.Otp.Invalid");
    }

    [Fact]
    public async Task AVerificationCode_CannotResetThePassword()
    {
        var account = await RegisterAndLoginAsync();
        var code = CodeIn((await WaitForMessageAsync(account.Email, Verification)).Text);
        using var reset = await SendAsync(HttpMethod.Post, "/api/identity/password/reset", null, new { identifier = account.Email, code, newPassword = NewPassword });

        await AssertCodeAsync(reset, HttpStatusCode.BadRequest, "ID.Otp.Invalid");
    }

    // ---------- Change (signed in) ----------

    [Fact]
    public async Task Change_KeepsThisDevice_AndSignsOutTheOthers()
    {
        var account = await RegisterAndLoginAsync();
        var other = await LoginTokensAsync(account.Email, Password);

        using (var wrong = await SendAsync(HttpMethod.Post, "/api/identity/password/change", account.AccessToken, new { currentPassword = "Not-It-123", newPassword = NewPassword }))
        {
            await AssertCodeAsync(wrong, HttpStatusCode.BadRequest, "ID.Password.CurrentIncorrect");
        }

        using (var same = await SendAsync(HttpMethod.Post, "/api/identity/password/change", account.AccessToken, new { currentPassword = Password, newPassword = Password }))
        {
            await AssertCodeAsync(same, HttpStatusCode.BadRequest, "ID.Password.SameAsCurrent");
        }

        using (var change = await SendAsync(HttpMethod.Post, "/api/identity/password/change", account.AccessToken, new { currentPassword = Password, newPassword = NewPassword }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        using var thisDevice = await SendAsync(HttpMethod.Get, "/api/identity/me", account.AccessToken);
        using var otherDevice = await SendAsync(HttpMethod.Get, "/api/identity/me", other.AccessToken);
        Assert.Equal(HttpStatusCode.OK, thisDevice.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, otherDevice.StatusCode);

        // This device keeps refreshing normally.
        using var refresh = await SendAsync(HttpMethod.Post, "/api/identity/auth/refresh", null, new { refreshToken = account.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    // ---------- Helpers ----------

    private sealed record Account(string Email, string LocalPhone, string E164, string AccessToken, string RefreshToken);

    private DevelopmentMessageLog MessageLog => factory.Services.GetRequiredService<DevelopmentMessageLog>();

    private static int Next() => Interlocked.Increment(ref _counter);

    private async Task<Account> RegisterAndLoginAsync()
    {
        var n = Next();
        var email = $"otp{n}.{Guid.NewGuid():N}@example.com";
        var national = $"10{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}";
        using (var register = await SendAsync(HttpMethod.Post, "/api/identity/register/individual", null, new
        {
            email,
            phone = "0" + national,
            password = Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "ar",
            acceptTerms = true,
            termsVersion = "2026-11",
        }))
        {
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        }

        var tokens = await LoginTokensAsync(email, Password);
        return new Account(email, "0" + national, "+20" + national, tokens.AccessToken, tokens.RefreshToken);
    }

    private async Task<(string AccessToken, string RefreshToken)> LoginTokensAsync(string identifier, string password)
    {
        using var login = await LoginAsync(identifier, password);
        var body = await Json(login);
        Assert.True(login.StatusCode == HttpStatusCode.OK, body.GetRawText());
        return (body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    private Task<HttpResponseMessage> LoginAsync(string identifier, string password) =>
        SendAsync(HttpMethod.Post, "/api/identity/auth/login", null, new { identifier, password, clientType = "mobile" });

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

    private static bool Verification(SentMessage message) => message.Subject?.Contains("رمز التحقق", StringComparison.Ordinal) == true;

    private static bool PasswordReset(SentMessage message) => message.Subject?.Contains("إعادة تعيين", StringComparison.Ordinal) == true;

    /// <summary>Messages are sent in the background: wait until the newest matching one for the recipient arrives.</summary>
    private async Task<SentMessage> WaitForMessageAsync(string recipient, Func<SentMessage, bool> kind)
    {
        for (var i = 0; i < 100; i++)
        {
            var message = MessageLog.For(recipient).FirstOrDefault(kind);
            if (message is not null)
            {
                return message;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException($"No message for {recipient}.");
    }

    private static string CodeIn(string text) => SixDigits().Match(text).Value;

    private static string Wrong(string code, int salt = 0) =>
        ((int.Parse(code, System.Globalization.CultureInfo.InvariantCulture) + 1 + salt) % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task AssertCodeAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = (await Json(response)).GetRawText();
        Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {body}");
        Assert.Contains(code, body, StringComparison.Ordinal);
    }

    private static JsonElement Payload(string jwt)
    {
        var segment = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        segment = segment.PadRight(segment.Length + ((4 - (segment.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Convert.FromBase64String(segment)).RootElement.Clone();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex SixDigits();
}
