using System.Text.Json;

namespace Spydersoft.HomeLens.Plugins;

/// <summary>A plugin a person can do something with, from a view that takes input.</summary>
public interface IPluginActions
{
    /// <summary>Carries out an action. The host fetches again afterwards.</summary>
    /// <exception cref="PluginConfigurationException">The action is unknown or cannot be done.</exception>
    Task ActAsync(PluginContext context, string action, JsonElement arguments, CancellationToken cancellationToken);
}

/// <summary>A plugin with more to show about one item than its fetched data holds.</summary>
public interface IPluginDetails
{
    /// <summary>The detail for a key, which must serialize to JSON, or null when there is none.</summary>
    Task<object?> DetailAsync(PluginContext context, string key, CancellationToken cancellationToken);
}

/// <summary>A plugin that hands files, such as photographs, to the screens.</summary>
public interface IPluginFiles
{
    Task<PluginFile?> FileAsync(PluginContext context, string key, CancellationToken cancellationToken);
}

public sealed record PluginFile(byte[] Content, string ContentType);
