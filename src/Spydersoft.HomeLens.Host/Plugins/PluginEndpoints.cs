using Microsoft.Extensions.FileProviders;

namespace Spydersoft.HomeLens.Host.Plugins;

public static class PluginEndpoints
{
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
                provider.GetRequiredService<ILoggerFactory>(), provider.GetRequiredService<TimeProvider>());
        });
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

        app.MapGet("/api/plugins/{id}/data", async (string id, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        {
            var plugin = plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null);
            if (plugin is null)
                return Results.NotFound();

            try
            {
                return Results.Ok(await plugin.Instance!.FetchAsync(plugin.Context!, cancellationToken));
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                loggers.CreateLogger($"Plugin.{id}").LogError(ex, "Fetch failed");
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            }
        });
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
