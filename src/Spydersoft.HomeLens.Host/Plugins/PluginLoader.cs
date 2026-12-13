using System.Text.Json;
using System.Text.RegularExpressions;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public static partial class PluginLoader
{
    private const string ManifestFile = "plugin.json";

    /// <summary>Loads every folder under <paramref name="root"/> that has a manifest. One bad plugin never stops the others.</summary>
    public static IReadOnlyList<LoadedPlugin> Load(
        string root, IReadOnlySet<string> disabled, ILoggerFactory loggerFactory, TimeProvider time)
    {
        var logger = loggerFactory.CreateLogger(typeof(PluginLoader));
        if (!System.IO.Directory.Exists(root))
        {
            logger.LogWarning("Plugins directory {Directory} does not exist", root);
            return [];
        }

        var plugins = new Dictionary<string, LoadedPlugin>(StringComparer.Ordinal);
        foreach (var directory in System.IO.Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            if (!File.Exists(Path.Combine(directory, ManifestFile)))
                continue;

            var plugin = LoadOne(directory, disabled, loggerFactory, time, logger);
            if (!plugins.TryAdd(plugin.Id, plugin))
                logger.LogError("Plugin id {PluginId} in {Directory} is already taken; ignoring it", plugin.Id, directory);
        }

        return [.. plugins.Values];
    }

    private static LoadedPlugin LoadOne(
        string directory, IReadOnlySet<string> disabled, ILoggerFactory loggerFactory, TimeProvider time, ILogger logger)
    {
        var folder = Path.GetFileName(directory);
        PluginManifest? manifest = null;
        try
        {
            manifest = JsonSerializer.Deserialize<PluginManifest>(
                File.ReadAllText(Path.Combine(directory, ManifestFile)), JsonSerializerOptions.Web);

            Require(manifest?.Id is { } id && IdPattern().IsMatch(id), "id must be lower-case letters, digits and hyphens");
            if (disabled.Contains(manifest!.Id))
                return new LoadedPlugin { Id = manifest.Id, Directory = directory, Manifest = manifest, Disabled = true };

            Require(manifest.ContractVersion == PluginContract.Version,
                $"built for contract version {manifest.ContractVersion}, this host has {PluginContract.Version}");
            Require(manifest.Widgets is not null, "widgets is missing");
            Require(!string.IsNullOrWhiteSpace(manifest.Assembly), "assembly is missing");

            var assemblyPath = Path.GetFullPath(Path.Combine(directory, manifest.Assembly));
            Require(assemblyPath.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.Ordinal),
                "assembly must be inside the plugin folder");
            Require(File.Exists(assemblyPath), "assembly file not found");

            var types = new PluginLoadContext(assemblyPath).LoadFromAssemblyPath(assemblyPath).GetExportedTypes()
                .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IHomeLensPlugin).IsAssignableFrom(t))
                .ToList();
            Require(types.Count == 1, $"expected one IHomeLensPlugin, found {types.Count}");

            var instance = (IHomeLensPlugin)Activator.CreateInstance(types[0])!;
            var refreshSeconds = instance.RefreshInterval.TotalSeconds;
            var context = new PluginContext(loggerFactory.CreateLogger($"Plugin.{manifest.Id}"), time);
            logger.LogInformation("Loaded plugin {PluginId} {Version}", manifest.Id, manifest.Version);
            return new LoadedPlugin
            {
                Id = manifest.Id, Directory = directory, Manifest = manifest, Instance = instance, Context = context,
                RefreshSeconds = refreshSeconds
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Plugin in {Directory} did not load", directory);
            var error = ex switch
            {
                InvalidPluginException => ex.Message,
                JsonException => "plugin.json is not valid",
                _ => $"failed to load ({ex.GetType().Name}); see the server log"
            };
            var id = manifest?.Id is { } value && IdPattern().IsMatch(value) ? value : folder;
            return new LoadedPlugin { Id = id, Directory = directory, Error = error };
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidPluginException(message);
    }

    private sealed class InvalidPluginException(string message) : Exception(message);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$")]
    private static partial Regex IdPattern();
}
