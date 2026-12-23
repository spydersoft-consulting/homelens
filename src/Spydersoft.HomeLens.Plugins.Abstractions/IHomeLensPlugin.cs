using Microsoft.Extensions.Logging;

namespace Spydersoft.HomeLens.Plugins;

/// <summary>Version of the contract. A plugin built for another version is not loaded.</summary>
public static class PluginContract
{
    /// <summary>The version this assembly defines.</summary>
    public const int Version = 1;
}

/// <summary>What the host gives a plugin for one fetch.</summary>
/// <param name="Logger">Logger scoped to the plugin.</param>
/// <param name="Time">The host's clock.</param>
/// <param name="Http">Client for outside calls. The host does not log or trace what it requests.</param>
/// <param name="Settings">An instance of <see cref="IHomeLensPlugin.SettingsType"/>, or null without one.</param>
public sealed record PluginContext(ILogger Logger, TimeProvider Time, HttpClient Http, object? Settings)
{
    /// <summary>The host's connection to Home Assistant, or null when there is none.</summary>
    public IHomeAssistant? HomeAssistant { get; init; }

    /// <summary>
    /// The options of each placed widget that has any, as <see cref="IHomeLensPlugin.WidgetOptionsType"/>, for a
    /// plugin whose widgets ask for data of their own.
    /// </summary>
    public IReadOnlyList<object> WidgetOptions { get; init; } = [];

    /// <summary>The connections named by the settings, keyed by id.</summary>
    public IReadOnlyDictionary<string, PluginConnection> Connections { get; init; } =
        new Dictionary<string, PluginConnection>();

    /// <summary>The connection a setting holds, or null when it holds none or it is gone.</summary>
    public PluginConnection? Connection(string? id) => id is null ? null : Connections.GetValueOrDefault(id);

    /// <summary>Takes over the screens for a while.</summary>
    public Action<ScreenNotice>? Notify { get; init; }

    /// <summary>The settings as their declared type.</summary>
    public TSettings SettingsAs<TSettings>() where TSettings : class =>
        Settings as TSettings ?? throw new InvalidOperationException($"Settings are not {typeof(TSettings).Name}.");
}

/// <param name="Key">A notice replaces an earlier one from the same plugin with the same key.</param>
public sealed record ScreenNotice(string Key, string Title, string? Message, bool Urgent, TimeSpan Duration);

/// <summary>The entry point of a plugin. A plugin assembly has exactly one, with a parameterless constructor.</summary>
public interface IHomeLensPlugin
{
    /// <summary>A class with a parameterless constructor whose properties are the plugin's settings.</summary>
    Type? SettingsType => null;

    /// <summary>
    /// What can differ for each placed widget. Screens see it, so it holds no secrets.
    /// </summary>
    Type? WidgetOptionsType => null;

    /// <summary>Kinds of connection this plugin adds to those the host has.</summary>
    IReadOnlyList<ConnectionType> ConnectionTypes => [];

    /// <summary>How long fetched data stays current.</summary>
    TimeSpan RefreshInterval { get; }

    /// <summary>Returns the data passed to the plugin's widgets. It must serialize to JSON.</summary>
    Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken);
}

/// <summary>Marks a setting that is stored encrypted and never shown again.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SecretAttribute : Attribute;

/// <summary>A plugin cannot run as configured. The message is shown to the user, so it must hold no secrets.</summary>
public sealed class PluginConfigurationException(string message) : Exception(message);
