using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// Registration end to end (HTTP → validation → handler → PostgreSQL). One test per gap in docs/build/07-registration.md.
/// </summary>
public sealed class RegistrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string IndividualUrl = "/api/identity/register/individual";
    private const string StoreUrl = "/api/identity/register/store";
    private const string GoodPassword = "Sharm-Sun-2026!";
    private static int _counter = 1000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ---------- Happy paths + normalisation ----------

    [Fact]
    public async Task Individual_Returns201_AndStoresNormalizedData()
    {
        var (email, localPhone, e164) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email.ToUpperInvariant().Replace("@EXAMPLE.COM", "@Example.COM", StringComparison.Ordinal), localPhone));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.False(body.GetProperty("isVerified").GetBoolean());

        var user = await LoadUserAsync(body.GetProperty("userId").GetGuid());
        var individual = Assert.IsType<Individual>(user);
        Assert.EndsWith("@example.com", individual.Email.Value, StringComparison.Ordinal); // domain lower-cased
        Assert.Equal(e164, individual.PhoneNumber.Value);                                   // "010…" → "+2010…"
        Assert.Equal(UserStatus.Active, individual.Status);
        Assert.Equal("2026-11", individual.AcceptedTermsVersion);
        Assert.NotNull(individual.TermsAcceptedAtUtc);
        Assert.NotEqual(GoodPassword, individual.PasswordHash);
        Assert.StartsWith("AQAAAA", individual.PasswordHash, StringComparison.Ordinal);     // PBKDF2 v3 format
    }

    [Fact]
    public async Task Store_Returns201_WithStoreNumber_AsDraft()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(StoreUrl, Store(email, phone));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Matches(@"^SS-\d{6,}$", body.GetProperty("storeNumber").GetString());
        Assert.Equal("Draft", body.GetProperty("verificationStatus").GetString());

        var store = Assert.IsType<Store>(await LoadUserAsync(body.GetProperty("userId").GetGuid()));
        Assert.Equal("restaurant", Assert.Single(store.Activities).Code.Value);
    }

    // ---------- Over-posting ----------

    [Fact]
    public async Task ServerControlledFields_InTheBody_AreIgnored()
    {
        var (email, phone, _) = NewIdentity();
        var body = new Dictionary<string, object?>(Individual(email, phone))
        {
            ["accountType"] = "Store",
            ["status"] = "Suspended",
            ["emailConfirmed"] = true,
            ["phoneConfirmed"] = true,
            ["id"] = Guid.Empty,
        };

        using var response = await Post(IndividualUrl, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await LoadUserAsync((await Json(response)).GetProperty("userId").GetGuid());
        Assert.IsType<Individual>(user);
        Assert.Equal(UserStatus.Active, user!.Status);
        Assert.False(user.EmailConfirmed);
        Assert.False(user.PhoneConfirmed);
    }

    // ---------- Duplicates and races ----------

    [Fact]
    public async Task SameEmail_InAnyCase_Returns409_EmailTaken()
    {
        var (email, phone, _) = NewIdentity();
        using var first = await Post(IndividualUrl, Individual(email, phone));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var (_, otherPhone, _) = NewIdentity();
        using var second = await Post(IndividualUrl, Individual(email.ToUpperInvariant(), otherPhone));

        await AssertError(second, HttpStatusCode.Conflict, "ID.User.EmailTaken", "email");
    }

    [Fact]
    public async Task SamePhone_InAnotherFormat_Returns409_PhoneTaken()
    {
        var (email, localPhone, e164) = NewIdentity();
        using var first = await Post(IndividualUrl, Individual(email, localPhone));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var (otherEmail, _, _) = NewIdentity();
        using var second = await Post(IndividualUrl, Individual(otherEmail, "00" + e164[1..]));

        await AssertError(second, HttpStatusCode.Conflict, "ID.User.PhoneTaken", "phone");
    }

    [Fact]
    public async Task ParallelRegistrations_WithTheSameEmail_OneWins_OthersGet409_Never500()
    {
        var (email, _, _) = NewIdentity();
        var requests = Enumerable.Range(0, 6).Select(_ => Post(IndividualUrl, Individual(email, NewIdentity().LocalPhone))).ToArray();
        var responses = await Task.WhenAll(requests);

        try
        {
            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
            Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task AbandonedUnverifiedRegistration_DoesNotReserveTheEmailForever()
    {
        var (email, phone, _) = NewIdentity();
        using var first = await Post(IndividualUrl, Individual(email, phone));
        var oldId = (await Json(first)).GetProperty("userId").GetGuid();

        // 8 days later, still unverified and never logged in.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await db.Database.ExecuteSqlAsync($"UPDATE identity.users SET created_at_utc = now() - interval '8 days' WHERE id = {oldId}", Ct);
        }

        using var second = await Post(IndividualUrl, Individual(email, phone));

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        await using var check = factory.Services.CreateAsyncScope();
        var old = await check.ServiceProvider.GetRequiredService<IdentityDbContext>().Users
            .IgnoreQueryFilters().SingleAsync(u => u.Id == new UserId(oldId), Ct);
        Assert.True(old.IsDeleted);
    }

    // ---------- Input checks ----------

    [Theory]
    [InlineData("Short1!", "ID.Password.TooShort")]
    [InlineData("password123", "ID.Password.TooCommon")]
    [InlineData("Password123", "ID.Password.TooCommon")]
    [InlineData("abababababab", "ID.Password.TooCommon")]
    public async Task WeakPassword_Returns400(string password, string expectedCode)
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, password: password));

        await AssertError(response, HttpStatusCode.BadRequest, expectedCode, "password");
    }

    [Fact]
    public async Task PasswordContainingThePhoneNumber_Returns400()
    {
        var (email, phone, e164) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, password: "my" + e164[^8..] + "!"));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Password.ContainsPersonalInfo", "password");
    }

    [Fact]
    public async Task DisposableEmail_Returns400()
    {
        var (_, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual($"x{Next()}@mailinator.com", phone));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Email.Disposable", "email");
    }

    [Theory]
    [InlineData("a..b@example.com")]
    [InlineData(".ab@example.com")]
    [InlineData("ab@exаmple.com")] // Cyrillic "а"
    [InlineData("ab@example")]
    public async Task MalformedEmail_Returns400(string email)
    {
        var (_, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Email.Invalid", "email");
    }

    [Theory]
    [InlineData("123")]
    [InlineData("+20123")]
    [InlineData("0100123")]
    public async Task InvalidPhone_Returns400(string phone)
    {
        var (email, _, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Phone.Invalid", "phone");
    }

    [Fact]
    public async Task ForeignNumber_IsAccepted()
    {
        var (email, _, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, $"+96650{Next() % 10_000_000:D7}"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task HiddenDirectionCharacter_InName_Returns400()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, firstName: "Mo\u202Ena"));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Text.InvalidCharacters", "firstName");
    }

    [Fact]
    public async Task TermsNotAccepted_Returns400()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, acceptTerms: false));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Terms.NotAccepted", "acceptTerms");
    }

    [Fact]
    public async Task OldTermsVersion_Returns400_WithTheCurrentVersion()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, termsVersion: "2025-01"));

        var body = await AssertError(response, HttpStatusCode.BadRequest, "ID.Terms.Outdated", "termsVersion");
        Assert.Contains("2026-11", body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnsupportedLanguage_Returns400()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, language: "fr"));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Registration.LanguageUnsupported", "preferredLanguage");
    }

    [Fact]
    public async Task SeveralBadFields_AreReportedTogether()
    {
        using var response = await Post(IndividualUrl, Individual("not-an-email", "123", password: "short"));

        var body = await Json(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fields = body.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToHashSet();
        Assert.Superset(new HashSet<string?> { "email", "phone", "password" }, fields);
    }

    [Fact]
    public async Task ErrorResponse_NeverEchoesThePassword()
    {
        const string secret = "password123";
        var (email, phone, _) = NewIdentity();
        using var response = await Post(IndividualUrl, Individual(email, phone, password: secret));

        Assert.DoesNotContain(secret, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    // ---------- Store-specific ----------

    [Theory]
    [InlineData("SouqSharm Official")]
    [InlineData("سوق شرم")]
    [InlineData("الإدارة")]
    [InlineData("Customer Support")]
    public async Task ReservedStoreName_Returns400(string name)
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(StoreUrl, Store(email, phone, storeName: new Dictionary<string, string> { ["ar"] = name }));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Store.NameReserved", "storeName");
    }

    [Fact]
    public async Task UnknownActivity_Returns400()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(StoreUrl, Store(email, phone, activity: "space-travel"));

        await AssertError(response, HttpStatusCode.BadRequest, "ID.Activity.NotAvailable", "activity");
    }

    [Fact]
    public async Task StoreName_InUnsupportedLanguage_Returns400()
    {
        var (email, phone, _) = NewIdentity();
        using var response = await Post(StoreUrl, Store(email, phone, storeName: new Dictionary<string, string> { ["fr"] = "Boutique" }));

        await AssertError(response, HttpStatusCode.BadRequest, "SK.LocalizedText.UnsupportedLanguage", "storeName");
    }

    [Fact]
    public async Task FailedStoreRegistration_DoesNotKeepTheAccount()
    {
        var (email, phone, _) = NewIdentity();
        using var bad = await Post(StoreUrl, Store(email, phone, ownerName: "Owner\u200B"));
        await AssertError(bad, HttpStatusCode.BadRequest, "ID.Store.OwnerNameInvalid", "ownerName");

        // Nothing was saved: the same email and phone can register right away.
        using var good = await Post(StoreUrl, Store(email, phone));
        Assert.Equal(HttpStatusCode.Created, good.StatusCode);
    }

    // ---------- Helpers ----------

    private static int Next() => Interlocked.Increment(ref _counter);

    /// <summary>Unique email + an Egyptian mobile typed locally ("010…") and its E.164 form.</summary>
    private static (string Email, string LocalPhone, string E164) NewIdentity()
    {
        var n = Next();
        var national = $"10{(DateTime.UtcNow.Ticks / 10 + n) % 100_000_000:D8}";
        return ($"user{n}.{Guid.NewGuid():N}@example.com", "0" + national, "+20" + national);
    }

    private static Dictionary<string, object?> Individual(
        string email,
        string phone,
        string password = GoodPassword,
        string firstName = "Mona",
        bool acceptTerms = true,
        string termsVersion = "2026-11",
        string language = "ar") => new()
        {
            ["email"] = email,
            ["phone"] = phone,
            ["password"] = password,
            ["firstName"] = firstName,
            ["lastName"] = "Hassan",
            ["preferredLanguage"] = language,
            ["acceptTerms"] = acceptTerms,
            ["termsVersion"] = termsVersion,
        };

    private static Dictionary<string, object?> Store(
        string email,
        string phone,
        Dictionary<string, string>? storeName = null,
        string activity = "restaurant",
        string ownerName = "Mona Hassan") => new()
        {
            ["email"] = email,
            ["phone"] = phone,
            ["password"] = GoodPassword,
            ["storeName"] = storeName ?? new Dictionary<string, string> { ["ar"] = "مطعم منى", ["en"] = "Mona's Kitchen" },
            ["ownerName"] = ownerName,
            ["activity"] = activity,
            ["preferredLanguage"] = "ar",
            ["acceptTerms"] = true,
            ["termsVersion"] = "2026-11",
        };

    private async Task<HttpResponseMessage> Post(string url, object body)
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        return await factory.CreateClient().PostAsJsonAsync(url, body, Ct);
    }

    private async Task<User?> LoadUserAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users
            .Include(u => ((Store)u).Activities)
            .SingleOrDefaultAsync(u => u.Id == new UserId(id), Ct);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

    /// <summary>The code may be the top-level one or one of the field errors (validation responses list them under "errors").</summary>
    private static async Task<JsonElement> AssertError(HttpResponseMessage response, HttpStatusCode status, string code, string field)
    {
        var body = await Json(response);
        Assert.True(status == response.StatusCode, $"Expected {status}, got {response.StatusCode}: {body.GetRawText()}");

        var matches = body.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array
            ? errors.EnumerateArray().Any(e => e.GetProperty("code").GetString() == code && e.GetProperty("field").GetString() == field)
            : false;
        matches |= body.GetProperty("code").GetString() == code;

        Assert.True(matches, $"Expected {code} on '{field}': {body.GetRawText()}");
        return body;
    }
}
