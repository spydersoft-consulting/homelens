using Spydersoft.HomeLens.Host.Screens;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.Extensions.FileProviders;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Host.Storage;

namespace Spydersoft.HomeLens.Host.Plugins;

public static class PluginEndpoints
{
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    public static void AddPlugins(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new PluginPackages(
            UploadDirectory(provider), provider.GetRequiredService<IReadOnlyList<LoadedPlugin>>()));
        services.AddSingleton<IReadOnlyList<LoadedPlugin>>(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var environment = provider.GetRequiredService<IHostEnvironment>();
            var root = Path.GetFullPath(configuration["Plugins:Directory"] ?? "plugins", environment.ContentRootPath);
            var disabled = configuration.GetSection("Plugins:Disabled").Get<string[]>() ?? [];
            var uploads = UploadDirectory(provider);
            var loggers = provider.GetRequiredService<ILoggerFactory>();
            PluginPackages.ApplyPending(uploads, loggers.CreateLogger<PluginPackages>());
            return PluginLoader.Load([root, uploads], disabled.ToHashSet(StringComparer.Ordinal), loggers);
        });
        services.AddSingleton(provider => new PluginFeeds(
            provider.GetRequiredService<ConnectionService>(),
            provider.GetKeyedService<HttpClient>(nameof(PluginFeeds)) ?? new HttpClient()));
        services.AddSingleton<PluginStateStore>();
        services.AddSingleton<PluginSettingsService>();
        services.AddSingleton<ConnectionService>();
        services.AddSingleton<PluginRuntime>();
        services.AddSingleton<ScreenHub>();
        services.AddSingleton(provider => new HomeAssistantService(
            provider.GetRequiredService<ConnectionService>(),
            provider.GetRequiredService<IConfiguration>(),
            provider.GetKeyedService<HttpClient>(nameof(HomeAssistantService)) ?? new HttpClient(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<HomeAssistantSocket>() ?? HomeAssistantRegistry.ConnectAsync,
            provider.GetRequiredService<ILogger<HomeAssistantService>>()));
        services.AddSingleton(provider => new OAuthService(
            provider.GetRequiredService<PluginSettingsService>(),
            provider.GetKeyedService<HttpClient>(nameof(OAuthService)) ?? new HttpClient(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<PluginScheduler>();
        services.AddHostedService(provider => provider.GetRequiredService<PluginScheduler>());
    }

    private static string UploadDirectory(IServiceProvider provider)
    {
        var configured = provider.GetRequiredService<IConfiguration>()["Plugins:UploadDirectory"];
        return configured is null
            ? Path.Combine(StorageSetup.DataDirectory(provider), "plugins")
            : Path.GetFullPath(configured, provider.GetRequiredService<IHostEnvironment>().ContentRootPath);
    }

    public static void UsePlugins(this WebApplication app, IEndpointRouteBuilder api)
    {
        var plugins = app.Services.GetRequiredService<IReadOnlyList<LoadedPlugin>>();
        api.MapInteraction(plugins);
        api.MapConnections(plugins,
            app.Services.GetKeyedService<HttpClient>(nameof(ConnectionService)) ?? new HttpClient());
        api.MapHomeAssistant();
        api.MapPackages();

        // Only each plugin's web folder is served. The server DLLs beside it are never reachable.
        foreach (var plugin in plugins.Where(p => p.Instance is not null && Directory.Exists(p.WebDirectory)))
        {
            app.UseStaticFiles(new StaticFileOptions
            {
                RequestPath = $"/plugins/{plugin.Id}/web",
                FileProvider = new PhysicalFileProvider(plugin.WebDirectory),
                // The manifest and entry keep their names across versions.
                OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache"
            });
        }

        api.MapGet("/plugins", (IConfiguration configuration) =>
                plugins.Select(plugin => Describe(plugin, RemoteEntry(plugin.Id, configuration)))).RequireAuthorization(AuthSetup.ScreenPolicy);

        api.MapGet("/events", (PluginStateStore states, DeviceStore devices, IHostApplicationLifetime lifetime,
                    HttpContext context) =>
                TypedResults.ServerSentEvents(Events(states, devices, DeviceId(context), lifetime.ApplicationStopping,
                    context.RequestAborted)))
            .RequireAuthorization(AuthSetup.ScreenPolicy);

        MapSettings(api.MapGroup("/plugins/{id}/settings").RequireAuthorization(AuthSetup.AdminPolicy), plugins);
    }

    private static void MapSettings(IEndpointRouteBuilder settingsApi, IReadOnlyList<LoadedPlugin> plugins)
    {
        settingsApi.MapGet("",
            async (string id, PluginSettingsService settings, CancellationToken cancellationToken) =>
                plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null) is { } plugin
                    ? Results.Ok(await settings.DescribeAsync(plugin, cancellationToken))
                    : Results.NotFound());

        settingsApi.MapGet("/widget", (string id) =>
            plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null) is { } plugin
                ? Results.Ok(plugin.Instance!.WidgetOptionsType is { } type ? SettingsSchema.Describe(type) : [])
                : Results.NotFound());

        settingsApi.MapGet("/schema", (string id) =>
            plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null) is { } plugin
                ? Results.Ok(plugin.Instance!.SettingsType is { } type ? SettingsSchema.Describe(type) : [])
                : Results.NotFound());

        settingsApi.MapPut("",
            async (string id, JsonObject values, PluginSettingsService settings, PluginScheduler scheduler,
                CancellationToken cancellationToken) =>
            {
                var plugin = plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null);
                if (plugin is null)
                    return Results.NotFound();

                if (await settings.SaveAsync(plugin, values, cancellationToken) is { } error)
                    return Results.BadRequest(new { error });

                scheduler.Refresh(id);
                return Results.NoContent();
            });
    }

    // Set only for a screen: an administrator's stream has no device to revoke.
    private static Guid? DeviceId(HttpContext context) =>
        Guid.TryParse(context.User.FindFirst(DeviceAuthenticationHandler.DeviceIdClaim)?.Value, out var id) ? id : null;

    private static async IAsyncEnumerable<SseItem<PluginState?>> Events(
        PluginStateStore states, DeviceStore devices, Guid? device, CancellationToken stopping,
        [EnumeratorCancellation] CancellationToken aborted)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, aborted);

        // The first ping starts the response; later ones stop proxies closing an idle one.
        await foreach (var state in states.WatchAsync(KeepAlive, linked.Token))
        {
            // A revoked screen stops receiving within one keep-alive.
            if (device is { } id && await devices.FindAsync(id, linked.Token) is null)
                yield break;

            yield return new SseItem<PluginState?>(state, state is null ? "ping" : "plugin");
        }
    }

    // A remote deployed on its own address replaces the one in the plugin's folder.
    private static Uri? RemoteEntry(string id, IConfiguration configuration) =>
        Uri.TryCreate(configuration[$"Plugins:Remotes:{id}"], UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https"
            ? uri
            : null;

    private static PluginDescription Describe(LoadedPlugin plugin, Uri? remote) => new(
        plugin.Id,
        plugin.Manifest?.Name ?? plugin.Id,
        plugin.Manifest?.Version,
        plugin.Disabled ? "disabled" : plugin.Instance is null ? "failed" : "loaded",
        plugin.Error,
        plugin.Instance is null ? null : remote?.AbsoluteUri ?? $"/plugins/{plugin.Id}/web/mf-manifest.json",
        remote?.GetLeftPart(UriPartial.Authority),
        plugin.Instance is null ? [] : plugin.Manifest!.Widgets,
        plugin.RefreshSeconds);

    private sealed record PluginDescription(
        string Id,
        string Name,
        string? Version,
        string Status,
        string? Error,
        string? Entry,
        string? RemoteOrigin,
        IReadOnlyList<PluginWidget> Widgets,
        double? RefreshSeconds);
}
