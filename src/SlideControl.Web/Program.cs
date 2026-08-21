using Scalar.AspNetCore;
using SlideControl.Core;
using SlideControl.Core.Polling;
using SlideControl.Infrastructure;
using SlideControl.Web;
using SlideControl.Web.Components;

var builder = WebApplication.CreateBuilder(args);

var dataDir = builder.Configuration["DATA_DIR"] ?? "/data";
var databasePath = Path.Combine(dataDir, "slidecontrol.db");
var dataProtectionKeysPath = Path.Combine(dataDir, "keys");

var pollIntervalSeconds = int.TryParse(builder.Configuration["POLL_INTERVAL_SECONDS"], out var seconds) ? seconds : 30;

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSlideCore(options => options.Interval = TimeSpan.FromSeconds(pollIntervalSeconds));
builder.Services.AddSlideInfrastructure(databasePath, dataProtectionKeysPath);

var app = builder.Build();

await app.Services.MigrateSlideDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// No HTTPS redirection: this is meant to run behind a NAS's Docker networking on
// plain HTTP (see README). Put a TLS-terminating reverse proxy in front of it if you
// want HTTPS - just make sure it allows WebSocket upgrades, since Blazor Server's
// live updates depend on one.
app.UseBasicAuthIfConfigured(builder.Configuration["WEBUI_USERNAME"], builder.Configuration["WEBUI_PASSWORD"]);

app.UseAntiforgery();

// Serves the repo-root openapi.yaml (copied into the build output by
// SlideControl.Web.csproj) and an in-app viewer for it. Both are registered after
// UseBasicAuthIfConfigured above so they're covered by the same gate as everything
// else. The viewer (Scalar) loads its JS bundle from a CDN, unlike the rest of this
// app - see openapi.yaml's own description for what it documents.
app.MapGet("/openapi.yaml", () =>
    Results.File(Path.Combine(AppContext.BaseDirectory, "openapi.yaml"), "application/yaml"));

app.MapScalarApiReference("/api-docs", options =>
{
    options.WithTitle("Slide local HTTP API");
    options.WithOpenApiRoutePattern("/openapi.yaml");
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
