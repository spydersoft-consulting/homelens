using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>A folder in the plugins directory, whether or not it loaded.</summary>
public sealed class LoadedPlugin
{
    public required string Id { get; init; }
    public required string Directory { get; init; }
    public PluginManifest? Manifest { get; init; }
    public IHomeLensPlugin? Instance { get; init; }
    public PluginContext? Context { get; init; }
    public double? RefreshSeconds { get; init; }

    /// <summary>Why the plugin did not load. Safe to show: it holds no server paths.</summary>
    public string? Error { get; init; }

    public bool Disabled { get; init; }

    public string WebDirectory => Path.Combine(Directory, "web");
}
