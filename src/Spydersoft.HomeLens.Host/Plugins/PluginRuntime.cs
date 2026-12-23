using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Layouts;
using Spydersoft.HomeLens.Host.Screens;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>Calls into plugins, giving each its own HTTP client and logger.</summary>
public sealed class PluginRuntime(
    PluginSettingsService settings, HomeAssistantService home, ScreenHub screens,
    ConnectionService connections, IDbContextFactory<HomeLensDbContext> contexts,
    ILoggerFactory loggers, TimeProvider time) : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, Lazy<HttpClient>> _clients = new(StringComparer.Ordinal);

    public async Task<T> CallAsync<T>(
        LoadedPlugin plugin, Func<PluginContext, CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        var context = await ContextAsync(plugin, timeout.Token);
        // Traces record full URLs; a private calendar address is itself the credential.
        using (SuppressInstrumentationScope.Begin())
        {
            return await call(context, timeout.Token).WaitAsync(timeout.Token);
        }
    }

    /// <summary>For what needs only the settings, not the network.</summary>
    public async Task<T> SettingsContextAsync<T>(
        LoadedPlugin plugin, Func<PluginContext, T> read, CancellationToken cancellationToken) =>
        read(await ContextAsync(plugin, cancellationToken));

    private async Task<PluginContext> ContextAsync(LoadedPlugin plugin, CancellationToken cancellationToken)
    {
        var loaded = await settings.LoadAsync(plugin, cancellationToken);
        return new(loggers.CreateLogger($"Plugin.{plugin.Id}"), time, Client(plugin.Id), loaded)
        {
            WidgetOptions = await WidgetOptionsAsync(plugin, cancellationToken),
            Connections = await connections.ForAsync(loaded, cancellationToken),
            HomeAssistant = await home.ConfiguredAsync(cancellationToken) ? home : null,
            Notify = notice => screens.Post(new Notice(Guid.NewGuid(), notice.Title, notice.Message,
                notice.Urgent ? "alert" : "info", time.GetUtcNow() + notice.Duration, null, null, null,
                $"{plugin.Id}/{notice.Key}"))
        };
    }

    private async Task<IReadOnlyList<object>> WidgetOptionsAsync(
        LoadedPlugin plugin, CancellationToken cancellationToken)
    {
        if (plugin.Instance?.WidgetOptionsType is not { } type)
            return [];

        await using var database = await contexts.CreateDbContextAsync(cancellationToken);
        var layouts = await database.Layouts.AsNoTracking().ToListAsync(cancellationToken);
        var options = new List<object>();
        foreach (var tile in layouts.SelectMany(l => LayoutEndpoints.Describe(l).Tiles))
        {
            if (tile.Plugin != plugin.Id || tile.Options is not { Count: > 0 })
                continue;

            try
            {
                if (tile.Options.Deserialize(type, JsonSerializerOptions.Web) is { } value)
                    options.Add(value);
            }
            catch (JsonException)
            {
                // Saved for an earlier version of the plugin.
            }
        }

        return options;
    }

    public void Dispose()
    {
        foreach (var client in _clients.Values.Where(c => c.IsValueCreated))
            client.Value.Dispose();
    }

    // Not IHttpClientFactory: its handlers log request URLs, which can carry secrets.
    private HttpClient Client(string id) => _clients.GetOrAdd(id, _ => new Lazy<HttpClient>(() =>
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.All,
            // Plugins that need a session keep it themselves, so one plugin's cookies never follow another's calls.
            UseCookies = false
        })
        {
            MaxResponseContentBufferSize = 10 * 1024 * 1024
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; HomeLens)");
        return client;
    })).Value;
}
