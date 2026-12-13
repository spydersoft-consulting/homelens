using Microsoft.Extensions.Logging;

namespace Spydersoft.HomeLens.Plugins;

/// <summary>Version of the contract. A plugin built for another version is not loaded.</summary>
public static class PluginContract
{
    /// <summary>The version this assembly defines.</summary>
    public const int Version = 1;
}

/// <summary>What the host gives a plugin.</summary>
/// <param name="Logger">Logger scoped to the plugin.</param>
/// <param name="Time">The host's clock.</param>
public sealed record PluginContext(ILogger Logger, TimeProvider Time);

/// <summary>The entry point of a plugin. A plugin assembly has exactly one, with a parameterless constructor.</summary>
public interface IHomeLensPlugin
{
    /// <summary>How long fetched data stays current.</summary>
    TimeSpan RefreshInterval { get; }

    /// <summary>Returns the data passed to the plugin's widgets. It must serialize to JSON.</summary>
    Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken);
}
