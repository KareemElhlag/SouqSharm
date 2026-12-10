using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.Notifications.Development;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>The bootstrap admin for the MVP flow checks. Each test class gets its own factory and database.</summary>
public sealed class MvpApiFactory : ApiFactory
{
    public const string AdminEmail = "mvp-admin@souqsharm.test";
    public const string Password = "Sharm-Sun-2026!";

    protected override IEnumerable<(string Key, string Value)> ExtraSettings() =>
    [
        ("Platform:RateLimiting:StrictPermitLimit", "100000"),
        ("Identity:Staff:Bootstrap:Email", AdminEmail),
        ("Identity:Staff:Bootstrap:Phone", "+201009990004"),
        ("Identity:Staff:Bootstrap:Password", Password),
    ];
}

/// <summary>
/// Builds MVP test data through the HTTP contract only: customers (verified or not), active stores with a linked
/// merchant, and approved or pending products and activities. Emails, phones and slugs are unique per call.
/// </summary>
internal sealed partial class MvpApi(MvpApiFactory factory)
{
    private static int _counter = 7_300_000;

    public sealed record Account(Guid UserId, string Email, string Token);

    public sealed record Seller(Guid StoreId, Account Owner);

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public DateOnly Today => factory.Services.GetRequiredService<IClock>().TodayUtc;

    public static Dictionary<string, string> Names(string en) =>
        new() { ["ar"] = "اختبار " + en, ["en"] = en, ["ru"] = "Тест " + en };

    public static string Unique(string prefix) => $"{prefix}-{Next()}";

    // ---------- accounts

    public async Task<string> AdminAsync()
    {
        SkipWithoutDatabase();
        foreach (var service in factory.Services.GetServices<IHostedService>().Where(s => s.GetType().Name == "StaffBootstrap"))
        {
            await service.StartAsync(Ct);
        }

        return await LoginAsync(MvpApiFactory.AdminEmail);
    }

    public Task<Account> CustomerAsync(bool verified = true) => RegisterAsync("/api/identity/register/individual", verified);

    public Task<Account> MerchantAsync() => RegisterAsync("/api/identity/register/merchant", verified: true);

    private async Task<Account> RegisterAsync(string route, bool verified)
    {
        var n = Next();
        var email = $"mvp{n}.{Guid.NewGuid():N}@example.com";
        var registered = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, route, null, new
        {
            email,
            phone = $"010{n:D8}",
            password = MvpApiFactory.Password,
            firstName = "Mona",
            lastName = "Hassan",
            preferredLanguage = "en",
            acceptTerms = true,
            termsVersion = "2026-11",
        });
        var userId = registered.GetProperty("userId").GetGuid();

        var token = await LoginAsync(email);
        if (verified)
        {
            var code = await VerificationCodeAsync(email, token);
            await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, "/api/identity/verification/email/confirm", token, new { code });
            token = await LoginAsync(email); // a fresh token carries the verified claim
        }

        return new Account(userId, email, token);
    }

    private async Task<string> VerificationCodeAsync(string email, string token)
    {
        var log = factory.Services.GetRequiredService<DevelopmentMessageLog>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            for (var i = 0; i < 50; i++)
            {
                var message = log.For(email).FirstOrDefault(m => SixDigits().IsMatch(m.Text));
                if (message is not null)
                {
                    return SixDigits().Match(message.Text).Value;
                }

                await Task.Delay(100, Ct);
            }

            // Registration sends the code in the background; ask once more if it has not arrived.
            using var send = await SendAsync(HttpMethod.Post, "/api/identity/verification/email/send", token);
        }

        throw new TimeoutException($"No verification code for {email}.");
    }

    public async Task<string> LoginAsync(string identifier)
    {
        var body = await ExpectAsync(HttpStatusCode.OK, HttpMethod.Post, "/api/identity/auth/login", null, new
        {
            identifier,
            password = MvpApiFactory.Password,
            clientType = "mobile",
        });
        return body.GetProperty("accessToken").GetString()!;
    }

    // ---------- stores

    /// <summary>A Draft store with an approved profile and no owner yet (Products = 1, Activities = 4).</summary>
    public async Task<Guid> DraftStoreAsync(string admin, int capabilities)
    {
        var category = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/admin/store-categories", admin, new
        {
            slug = Unique("mvp-store-cat"),
            names = Names("Shops"),
            allowsDirectContact = false,
            defaultCapabilities = capabilities,
        });

        var store = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/admin/stores", admin, new
        {
            categoryId = category.GetProperty("id").GetGuid(),
            currency = "EGP",
            sourceLanguage = "en",
            name = "MVP store",
            description = (string?)null,
        });
        var storeId = store.GetProperty("storeId").GetGuid();

        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/admin/stores/{storeId}/profile", admin, new
        {
            sourceLanguage = "en",
            names = Names("MVP store"),
            descriptions = (Dictionary<string, string>?)null,
        });
        return storeId;
    }

    /// <summary>An Active store owned by a new verified merchant.</summary>
    public async Task<Seller> ActiveStoreAsync(string admin, int capabilities)
    {
        var owner = await MerchantAsync();
        var storeId = await DraftStoreAsync(admin, capabilities);
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/admin/stores/{storeId}/owner", admin, new { userId = owner.UserId });
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/admin/stores/{storeId}/activate", admin);
        return new Seller(storeId, owner);
    }

    // ---------- products

    public async Task<Guid> ProductCategoryAsync(string admin)
    {
        var body = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/admin/product-categories", admin, new
        {
            slug = Unique("mvp-products"),
            names = Names("Gifts"),
            parentId = (Guid?)null,
        });
        return body.GetProperty("id").GetGuid();
    }

    public async Task<Guid> PendingProductAsync(Seller seller, Guid categoryId, string name, decimal price = 250m, int stock = 5)
    {
        var body = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/merchant/products", seller.Owner.Token, new
        {
            categoryId,
            sourceLanguage = "en",
            name,
            description = (string?)null,
            features = (string[]?)null,
            price,
            barcode = (string?)null,
            sku = (string?)null,
            initialStock = stock,
        });
        return body.GetProperty("id").GetGuid();
    }

    public async Task<uint> ProductVersionAsync(string admin, Guid productId) =>
        (await ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/admin/products/{productId}", admin)).GetProperty("version").GetUInt32();

    public async Task ApproveProductAsync(string admin, Guid productId, string name) =>
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/admin/products/{productId}/approve", admin, new
        {
            version = await ProductVersionAsync(admin, productId),
            names = Names(name),
            descriptions = (Dictionary<string, string>?)null,
            features = (Dictionary<string, string>[]?)null,
        });

    public async Task<Guid> ApprovedProductAsync(string admin, Seller seller, Guid categoryId, string name, decimal price = 250m, int stock = 5)
    {
        var productId = await PendingProductAsync(seller, categoryId, name, price, stock);
        await ApproveProductAsync(admin, productId, name);
        return productId;
    }

    // ---------- activities

    public async Task<Guid> ActivityCategoryAsync(string admin)
    {
        var body = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/admin/bookable-categories", admin, new
        {
            kind = "activity",
            slug = Unique("mvp-activities"),
            names = Names("Sea trips"),
            parentId = (Guid?)null,
        });
        return body.GetProperty("id").GetGuid();
    }

    /// <summary>A daily activity at 09:00 for 1–10 people, 300 per person, waiting for review.</summary>
    public async Task<Guid> PendingActivityAsync(Seller seller, Guid categoryId, string name)
    {
        var body = await ExpectAsync(HttpStatusCode.Created, HttpMethod.Post, "/api/merchant/activities", seller.Owner.Token, new
        {
            categoryId,
            sourceLanguage = "en",
            name,
            description = (string?)null,
            highlights = (string[]?)null,
            price = 300m,
            priceUnit = "per_person",
            durationMinutes = 180,
            deliveryMode = "on_site",
            latitude = 27.91m,
            longitude = 34.33m,
            areaCode = (string?)null,
            details = new
            {
                v = 1,
                schedule = new { type = "daily", startTimes = new[] { "09:00" } },
                capacity = new { minPeople = 1, maxPeople = 10 },
            },
        });
        return body.GetProperty("id").GetGuid();
    }

    public async Task ApproveActivityAsync(string admin, Guid bookableId, string name)
    {
        var version = (await ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/admin/bookables/{bookableId}", admin)).GetProperty("version").GetUInt32();
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Post, $"/api/admin/bookables/{bookableId}/approve", admin, new
        {
            version,
            names = Names(name),
            descriptions = (Dictionary<string, string>?)null,
            highlights = (Dictionary<string, string>[]?)null,
            details = (object?)null,
        });
    }

    public async Task<Guid> ApprovedActivityAsync(string admin, Seller seller, Guid categoryId, string name)
    {
        var bookableId = await PendingActivityAsync(seller, categoryId, name);
        await ApproveActivityAsync(admin, bookableId, name);
        return bookableId;
    }

    // ---------- HTTP

    /// <summary>Sends the request, asserts the status (the body is in the failure message) and returns the JSON body.</summary>
    public async Task<JsonElement> ExpectAsync(
        HttpStatusCode status, HttpMethod method, string url, string? bearer, object? body = null, string? idempotencyKey = null)
    {
        using var response = await SendAsync(method, url, bearer, body, idempotencyKey);
        var json = await JsonAsync(response);
        var text = json.ValueKind == JsonValueKind.Undefined ? string.Empty : json.GetRawText();
        Assert.True(response.StatusCode == status, $"{method} {url}: expected {(int)status}, got {(int)response.StatusCode} {text}");
        return json;
    }

    public async Task<HttpStatusCode> StatusAsync(HttpMethod method, string url, string? bearer, object? body = null, string? idempotencyKey = null)
    {
        using var response = await SendAsync(method, url, bearer, body, idempotencyKey);
        return response.StatusCode;
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? bearer, object? body = null, string? idempotencyKey = null)
    {
        SkipWithoutDatabase();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        using var request = new HttpRequestMessage(method, url);
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Ct);
    }

    public static IEnumerable<Guid> Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private void SkipWithoutDatabase()
    {
        if (factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }
    }

    private static int Next() => Interlocked.Increment(ref _counter);

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex SixDigits();
}
