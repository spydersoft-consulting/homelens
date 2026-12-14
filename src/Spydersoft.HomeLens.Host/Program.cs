using System.Reflection;
using Microsoft.AspNetCore.HttpOverrides;
using Spydersoft.HomeLens.Host;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Host.Layouts;
using Spydersoft.HomeLens.Host.Screens;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Host.Storage;
using Spydersoft.Platform.Hosting.StartupExtensions;
using Spydersoft.Platform.Hosting.Telemetry;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddInMemoryCollection(HomeAssistantAddOn.Settings(
    Environment.GetEnvironmentVariable("SUPERVISOR_TOKEN"), "/data/options.json"));

builder.AddSpydersoftTelemetry(typeof(Program).Assembly,
    new ConfigurationFunctions
    {
        AspNetFilterFunction = context => !IsHealthCheckPath(context.Request.Path.Value)
    })
    .AddSpydersoftSerilog(true);
var healthCheckOptions = builder.AddSpydersoftHealthChecks();

builder.Services.AddStorage();
builder.Services.AddPlugins();
builder.AddHomeLensAuth();
builder.Services.AddOpenApi("v1");

var app = builder.Build();

// Behind a gateway the original scheme arrives in X-Forwarded-Proto; the sign-in redirect needs it. The proxy's
// address is not knowable here, so any caller is believed, about the scheme only.
var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto };
forwarded.KnownIPNetworks.Clear();
forwarded.KnownProxies.Clear();
app.UseForwardedHeaders(forwarded);
app.UseSpydersoftRequestLogging();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseSpydersoftHealthChecks(healthCheckOptions);
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
app.MapOpenApi("/api/openapi/{documentName}.json");

var api = app.MapGroup("/api/v1");
api.MapGet("/info", () => new { name = "HomeLens", version });
api.MapAuth();
api.MapLayouts();
api.MapScreens();
app.UsePlugins(api);

// Unknown API paths are errors, not the SPA.
app.Map("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

await app.InitializeStorageAsync();
await app.Services.GetRequiredService<ConnectionService>().MigrateAsync(app.Logger, CancellationToken.None);
await app.RunAsync();

static bool IsHealthCheckPath(string? path) =>
    string.Equals(path, "/livez", StringComparison.OrdinalIgnoreCase) ||
    string.Equals(path, "/readyz", StringComparison.OrdinalIgnoreCase);
