using System.Text.Json;
using System.Text.RegularExpressions;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public static partial class PluginLoader
{
    internal const string ManifestFile = "plugin.json";

    /// <summary>Loads every folder under each root that has a manifest. One bad plugin never stops the others.</summary>
    /// <remarks>Folders whose names start with a dot are skipped. Of two plugins with one id, the first wins.</remarks>
    public static IReadOnlyList<LoadedPlugin> Load(
        IReadOnlyList<string> roots, IReadOnlySet<string> disabled, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger(typeof(PluginLoader));
        var plugins = new Dictionary<string, LoadedPlugin>(StringComparer.Ordinal);
        foreach (var root in roots)
        {
            if (!System.IO.Directory.Exists(root))
            {
                logger.LogDebug("Plugins directory {Directory} does not exist", root);
                continue;
            }

            foreach (var directory in System.IO.Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
            {
                if (Path.GetFileName(directory).StartsWith('.') || !File.Exists(Path.Combine(directory, ManifestFile)))
                    continue;

                var plugin = LoadOne(directory, disabled, logger);
                if (!plugins.TryAdd(plugin.Id, plugin))
                    logger.LogError("Plugin id {PluginId} in {Directory} is already taken; ignoring it", plugin.Id, directory);
            }
        }

        return [.. plugins.Values.OrderBy(p => p.Id, StringComparer.Ordinal)];
    }

    /// <summary>What is wrong with a plugin folder's manifest, or null. Runs none of the plugin's code.</summary>
    internal static string? Check(PluginManifest? manifest, string directory)
    {
        if (manifest?.Id is not { } id || !IdPattern().IsMatch(id))
            return "id must be lower-case letters, digits and hyphens";
        if (manifest.ContractVersion != PluginContract.Version)
            return $"built for contract version {manifest.ContractVersion}, this host has {PluginContract.Version}";
        if (manifest.Widgets is null)
            return "widgets is missing";
        if (manifest.Widgets.Any(w => string.IsNullOrWhiteSpace(w.Id) ||
                (w.Kind is null ? string.IsNullOrWhiteSpace(w.Expose) : w.Kind is not ("list" or "stat"))))
            return "each widget needs an id, and either expose or a kind of list or stat";
        if (string.IsNullOrWhiteSpace(manifest.Assembly))
            return "assembly is missing";

        var assemblyPath = Path.GetFullPath(Path.Combine(directory, manifest.Assembly));
        if (!assemblyPath.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return "assembly must be inside the plugin folder";

        return File.Exists(assemblyPath) ? null : "assembly file not found";
    }

    private static LoadedPlugin LoadOne(
        string directory, IReadOnlySet<string> disabled, ILogger logger)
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

            if (Check(manifest, directory) is { } invalid)
                throw new InvalidPluginException(invalid);

            var assemblyPath = Path.GetFullPath(Path.Combine(directory, manifest.Assembly));

            var types = new PluginLoadContext(assemblyPath).LoadFromAssemblyPath(assemblyPath).GetExportedTypes()
                .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IHomeLensPlugin).IsAssignableFrom(t))
                .ToList();
            Require(types.Count == 1, $"expected one IHomeLensPlugin, found {types.Count}");

            var instance = (IHomeLensPlugin)Activator.CreateInstance(types[0])!;
            var refreshSeconds = instance.RefreshInterval.TotalSeconds;
            Require(instance.SettingsType?.GetConstructor(Type.EmptyTypes) is not null || instance.SettingsType is null,
                "settings type needs a parameterless constructor");
            logger.LogInformation("Loaded plugin {PluginId} {Version}", manifest.Id, manifest.Version);
            return new LoadedPlugin
            {
                Id = manifest.Id, Directory = directory, Manifest = manifest, Instance = instance,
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
