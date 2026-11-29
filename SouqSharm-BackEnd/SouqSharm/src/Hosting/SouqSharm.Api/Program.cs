using SouqSharm.Api.Diagnostics;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.SharedKernel.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Shared platform: errors, logging, localization, security headers, CORS, rate limiting, health, OpenAPI.
builder.AddPlatform();
builder.Services.AddSharedKernelInfrastructure();

// Modules (one line each). Diagnostics exists only in Development.
if (builder.Environment.IsDevelopment())
{
    builder.AddModule<DiagnosticsModule>();
}

var app = builder.Build();

app.UsePlatform();
app.MapPlatformEndpoints();

app.MapGet("/", () => TypedResults.Ok(new { name = "SouqSharm API", status = "running" }))
   .WithName("Root");

app.Run();
