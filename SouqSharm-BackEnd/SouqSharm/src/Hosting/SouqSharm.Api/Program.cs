using SouqSharm.Api.Diagnostics;
using SouqSharm.Api.Platform;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Bookables.Api;
using SouqSharm.Commerce.Api;
using SouqSharm.Identity.Api;
using SouqSharm.Listings.Api;
using SouqSharm.Reviews.Api;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedServices.NotificationCenter.Api;
using SouqSharm.SharedServices.Storage.Api;
using SouqSharm.Stores.Api;
using SouqSharm.SharedServices.Notifications;

var builder = WebApplication.CreateBuilder(args);

// Shared platform: errors, logging, localization, security headers, CORS, rate limiting, health, OpenAPI.
builder.AddPlatform();
builder.Services.AddSharedKernelInfrastructure();
builder.Services.AddNotifications(builder.Configuration);

// Modules (one line each). Diagnostics exists only in Development.
builder.AddModule<NotificationCenterModule>();
builder.AddModule<IdentityModule>();
builder.AddModule<StorageModule>();
builder.AddModule<StoresModule>();
builder.AddModule<ListingsModule>();
builder.AddModule<ReviewsModule>();
builder.AddModule<CommerceModule>();
builder.AddModule<BookablesModule>();
builder.AddModule<PlatformAdminModule>();
if (builder.Environment.IsDevelopment())
{
    builder.AddModule<DiagnosticsModule>();
}

var app = builder.Build();

app.UsePlatform();
app.MapPlatformEndpoints();

app.MapGet("/", () => TypedResults.Ok(new { name = "SouqSharm API", status = "running" }))
   .WithName("Root")
   .WithSummary("API status.")
   .WithDescription("Who: anyone (anonymous). Name and running state of the API; no dependency is checked (see /health/ready).")
   .AllowAnonymous();

app.Run();
