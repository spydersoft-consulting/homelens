using System.Text.Json;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>What the screens know about one plugin.</summary>
/// <param name="Stale">The data is from before the latest fetch, which failed.</param>
/// <param name="Error">Safe to show: it holds no secrets.</param>
public sealed record PluginState(string Id, JsonElement? Data, bool Stale, string? Error, DateTimeOffset? UpdatedAt);
