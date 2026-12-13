using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.Extensions.FileProviders;

namespace Spydersoft.HomeLens.Host.Plugins;

public static class PluginEndpoints
{
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    public static void AddPlugins(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IReadOnlyList<LoadedPlugin>>(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var environment = provider.GetRequiredService<IHostEnvironment>();
            var root = Path.GetFullPath(configuration["Plugins:Directory"] ?? "plugins", environment.ContentRootPath);
            var disabled = configuration.GetSection("Plugins:Disabled").Get<string[]>() ?? [];
            return PluginLoader.Load(root, disabled.ToHashSet(StringComparer.Ordinal),
                provider.GetRequiredService<ILoggerFactory>());
        });
        services.AddSingleton<PluginStateStore>();
        services.AddSingleton<PluginSettingsService>();
        services.AddSingleton<PluginScheduler>();
        services.AddHostedService(provider => provider.GetRequiredService<PluginScheduler>());
    }

    public static void UsePlugins(this WebApplication app)
    {
        var plugins = app.Services.GetRequiredService<IReadOnlyList<LoadedPlugin>>();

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

        app.MapGet("/api/plugins", () => plugins.Select(Describe));

        app.MapGet("/api/events", (PluginStateStore states, IHostApplicationLifetime lifetime, HttpContext context) =>
            TypedResults.ServerSentEvents(Events(states, lifetime.ApplicationStopping, context.RequestAborted)));

        // There is no sign-in yet, so settings are reachable only where that is deliberately allowed.
        if (app.Configuration.GetValue<bool>("Admin:AllowAnonymous"))
            MapSettings(app, plugins);
    }

    private static void MapSettings(WebApplication app, IReadOnlyList<LoadedPlugin> plugins)
    {
        app.MapGet("/api/plugins/{id}/settings",
            async (string id, PluginSettingsService settings, CancellationToken cancellationToken) =>
                plugins.Any(p => p.Id == id && p.Instance is not null)
                    ? Results.Ok(await settings.DescribeAsync(id, cancellationToken))
                    : Results.NotFound());

        app.MapPut("/api/plugins/{id}/settings",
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

    private static async IAsyncEnumerable<SseItem<PluginState?>> Events(
        PluginStateStore states, CancellationToken stopping, [EnumeratorCancellation] CancellationToken aborted)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, aborted);

        // The first ping starts the response; later ones stop proxies closing an idle one.
        await foreach (var state in states.WatchAsync(KeepAlive, linked.Token))
            yield return new SseItem<PluginState?>(state, state is null ? "ping" : "plugin");
    }

    private static PluginDescription Describe(LoadedPlugin plugin) => new(
        plugin.Id,
        plugin.Manifest?.Name ?? plugin.Id,
        plugin.Manifest?.Version,
        plugin.Disabled ? "disabled" : plugin.Instance is null ? "failed" : "loaded",
        plugin.Error,
        plugin.Instance is null ? null : $"/plugins/{plugin.Id}/web/mf-manifest.json",
        plugin.Instance is null ? [] : plugin.Manifest!.Widgets,
        plugin.RefreshSeconds);

    private sealed record PluginDescription(
        string Id,
        string Name,
        string? Version,
        string Status,
        string? Error,
        string? Entry,
        IReadOnlyList<PluginWidget> Widgets,
        double? RefreshSeconds);
}
