using System.Collections.Concurrent;
using System.Net;
using OpenTelemetry;
using Spydersoft.HomeLens.Host.Screens;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>Calls into plugins, giving each its own HTTP client and logger.</summary>
public sealed class PluginRuntime(
    PluginSettingsService settings, OAuthService oauth, HomeAssistantService home, ScreenHub screens,
    ConnectionService connections,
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
        if (plugin.Instance is IPluginOAuth provider && provider.Authorization(context) is { } request)
            context = context with { AccessToken = await oauth.AccessTokenAsync(plugin.Id, request, timeout.Token) };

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
            Connections = await connections.ForAsync(loaded, cancellationToken),
            HomeAssistant = await home.ConfiguredAsync(cancellationToken) ? home : null,
            Notify = notice => screens.Post(new Notice(Guid.NewGuid(), notice.Title, notice.Message,
                notice.Urgent ? "alert" : "info", time.GetUtcNow() + notice.Duration, null, null, null,
                $"{plugin.Id}/{notice.Key}"))
        };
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
