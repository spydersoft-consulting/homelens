using System.Reflection;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Host.Storage;
using Spydersoft.Platform.Hosting.StartupExtensions;
using Spydersoft.Platform.Hosting.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.AddSpydersoftTelemetry(typeof(Program).Assembly,
    new ConfigurationFunctions
    {
        AspNetFilterFunction = context => !IsHealthCheckPath(context.Request.Path.Value)
    })
    .AddSpydersoftSerilog(true);
var healthCheckOptions = builder.AddSpydersoftHealthChecks();

builder.Services.AddStorage();
builder.Services.AddPlugins();

var app = builder.Build();

app.UseSpydersoftRequestLogging();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseSpydersoftHealthChecks(healthCheckOptions);

var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
app.MapGet("/api/info", () => new { name = "HomeLens", version });

app.UsePlugins();

// Unknown API paths are errors, not the SPA.
app.Map("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

await app.InitializeStorageAsync();
await app.RunAsync();

static bool IsHealthCheckPath(string? path) =>
    string.Equals(path, "/livez", StringComparison.OrdinalIgnoreCase) ||
    string.Equals(path, "/readyz", StringComparison.OrdinalIgnoreCase);
