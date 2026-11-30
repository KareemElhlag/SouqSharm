using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// End-to-end checks that the host, Api.Shared, SharedKernel and the error catalog work together.
/// Each test documents one platform guarantee.
/// </summary>
public sealed class PlatformTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task UnhandledException_Returns500Unexpected_WithMatchingTraceIdHeader()
    {
        using var response = await Send(HttpMethod.Get, "/_diag/errors/exception");
        var body = await ReadJson(response);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("GEN.Unexpected", body.GetProperty("code").GetString());
        Assert.DoesNotContain("Diagnostic exception", body.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(body.GetProperty("traceId").GetString(), response.Headers.GetValues("X-Trace-Id").Single());
    }

    [Fact]
    public async Task BusinessError_IsLocalized_WithParameters()
    {
        using var response = await Send(HttpMethod.Get, "/_diag/errors/business", language: "ar");
        var body = await ReadJson(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("SK.Money.CurrencyMismatch", body.GetProperty("code").GetString());
        Assert.Equal("لا يمكن الجمع بين EGP و USD.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task DefaultLanguage_IsEnglish()
    {
        using var response = await Send(HttpMethod.Get, "/_diag/errors/business");
        var body = await ReadJson(response);

        Assert.Equal("Cannot combine EGP with USD.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task FluentValidation_Returns400Validation_WithCatalogKeysAndFields()
    {
        using var response = await Send(HttpMethod.Post, "/_diag/prices", new { amount = -1, currency = "" }, language: "ru");
        var body = await ReadJson(response);
        var errors = body.GetProperty("errors").EnumerateArray()
            .Select(e => $"{e.GetProperty("field").GetString()}:{e.GetProperty("code").GetString()}")
            .ToList();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("GEN.Validation", body.GetProperty("code").GetString());
        Assert.Equal("Одно или несколько полей заполнены неверно.", body.GetProperty("message").GetString());
        Assert.Contains("amount:VAL.GreaterThanOrEqual", errors);
        Assert.Contains("currency:VAL.Required", errors);
    }

    [Fact]
    public async Task ValidRequest_PassesValidation_ThenBusinessRulesRun()
    {
        using var ok = await Send(HttpMethod.Post, "/_diag/prices", new { amount = 150.25m, currency = "EGP" });
        using var notSupported = await Send(HttpMethod.Post, "/_diag/prices", new { amount = 1m, currency = "XYZ" });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(150.25m, (await ReadJson(ok)).GetProperty("amount").GetDecimal());
        Assert.Equal("SK.Currency.NotSupported", (await ReadJson(notSupported)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task UnknownRoute_ForAnAnonymousCaller_Returns401_NotRevealingWhichRoutesExist()
    {
        // The authorization fallback policy (signed-in user) also covers requests that match no endpoint: an anonymous
        // caller cannot tell a missing route from a protected one. Signed-in callers get 404 GEN.NotFound.
        using var response = await Send(HttpMethod.Get, "/does-not-exist");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("GEN.Unauthorized", (await ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task SecurityHeaders_ArePresent_EvenOnErrors()
    {
        using var response = await Send(HttpMethod.Get, "/does-not-exist");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(response.Headers.Contains("X-Trace-Id"));
    }

    [Fact]
    public async Task StrictRateLimit_Returns429TooManyRequests()
    {
        HttpStatusCode last = default;
        string? code = null;

        for (var i = 0; i < 6; i++)
        {
            using var response = await Send(HttpMethod.Get, "/_diag/limited");
            last = response.StatusCode;
            if (last == HttpStatusCode.TooManyRequests)
            {
                code = (await ReadJson(response)).GetProperty("code").GetString();
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
        Assert.Equal("GEN.TooManyRequests", code);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpoints_AreUp(string path)
    {
        // /health and /health/ready include the database checks.
        if (path != "/health/live" && factory.DatabaseSkipReason is not null)
        {
            Assert.Skip(factory.DatabaseSkipReason);
        }

        using var response = await Send(HttpMethod.Get, path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? json = null, string? language = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (json is not null)
        {
            request.Content = JsonContent.Create(json);
        }

        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        return await factory.CreateClient().SendAsync(request, Ct);
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
}
