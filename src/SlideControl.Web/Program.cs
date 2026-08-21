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

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
