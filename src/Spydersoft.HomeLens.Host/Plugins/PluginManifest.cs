namespace Spydersoft.HomeLens.Host.Plugins;

public sealed record PluginManifest(
    string Id,
    string Name,
    string Version,
    int ContractVersion,
    string Assembly,
    IReadOnlyList<PluginWidget> Widgets);

/// <param name="Id">Unique within the plugin.</param>
/// <param name="Expose">Module the remote exposes, without the leading "./".</param>
/// <param name="Kind">"list" or "stat" for a widget the shell draws itself, which has no Expose.</param>
/// <param name="Name">Tells a plugin's widgets apart in the layout editor.</param>
/// <param name="Description">A short line about the widget, shown where it is picked.</param>
public sealed record PluginWidget(
    string Id,
    string? Expose = null,
    string? Kind = null,
    string? Name = null,
    string? Description = null);
