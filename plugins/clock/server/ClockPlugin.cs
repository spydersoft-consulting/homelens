using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Clock;

public sealed record ClockData(bool Hour24);

public sealed class ClockPlugin : IHomeLensPlugin
{
    public TimeSpan RefreshInterval => TimeSpan.FromHours(1);

    public Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new ClockData(Hour24: true));
}
