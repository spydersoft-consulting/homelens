using System.Collections.Concurrent;
using System.Text.Json;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>Fetches from every loaded plugin on its own interval.</summary>
public sealed class PluginScheduler(
    IReadOnlyList<LoadedPlugin> plugins,
    PluginStateStore states,
    PluginRuntime runtime,
    ILoggerFactory loggers,
    TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _wake = new(StringComparer.Ordinal);

    /// <summary>Fetches again now, for example after a settings change.</summary>
    public void Refresh(string id)
    {
        var wake = Wake(id);
        if (wake.CurrentCount == 0)
            wake.Release();
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(plugins.Where(p => p.Instance is not null).Select(p => RunAsync(p, stoppingToken)));

    private SemaphoreSlim Wake(string id) => _wake.GetOrAdd(id, _ => new SemaphoreSlim(0));

    private async Task RunAsync(LoadedPlugin plugin, CancellationToken stoppingToken)
    {
        var logger = loggers.CreateLogger($"Plugin.{plugin.Id}");
        var failures = 0;

        // Yield so that a plugin that blocks does not hold up startup.
        await Task.Yield();

        while (!stoppingToken.IsCancellationRequested)
        {
            failures = await FetchAsync(plugin, logger, stoppingToken) ? 0 : Math.Min(failures + 1, 16);

            var interval = plugin.Instance!.RefreshInterval;
            var delay = failures == 0 ? interval : Min(interval, FirstRetry * Math.Pow(2, failures - 1));
            try
            {
                await Wake(plugin.Id).WaitAsync(delay < MinInterval ? MinInterval : delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task<bool> FetchAsync(LoadedPlugin plugin, ILogger logger, CancellationToken stoppingToken)
    {
        try
        {
            var data = await runtime.CallAsync(plugin, plugin.Instance!.FetchAsync, stoppingToken);

            var json = data is null
                ? (JsonElement?)null
                : JsonSerializer.SerializeToElement(data, data.GetType(), JsonSerializerOptions.Web);
            states.Set(new PluginState(plugin.Id, json, false, null, time.GetUtcNow()));
            return true;
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            string error;
            if (ex is PluginConfigurationException)
            {
                error = ex.Message;
                logger.LogWarning("Not configured: {Reason}", ex.Message);
            }
            else
            {
                error = "fetch failed; see the server log";
                logger.LogError(ex, "Fetch failed");
            }

            var last = states.Get(plugin.Id);
            states.Set(new PluginState(plugin.Id, last?.Data, true, error, last?.UpdatedAt));
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
}
