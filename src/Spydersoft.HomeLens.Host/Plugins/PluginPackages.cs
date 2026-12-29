using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>
/// Plugins added from the administration page, one folder per id. Additions and removals wait in <c>.pending</c> and
/// <c>.remove</c> until the next start, so nothing a running plugin has open is touched.
/// </summary>
public sealed partial class PluginPackages(string root, IReadOnlyList<LoadedPlugin> loaded)
{
    public const long MaxUpload = 50 * 1024 * 1024;
    private const long MaxExtracted = 200 * 1024 * 1024;
    private const int MaxFiles = 2000;

    private const string Pending = ".pending";
    private const string Removals = ".remove";
    private const string SourceFile = ".package.json";
    private const string NupkgContent = "homelens/";

    [GeneratedRegex("/{2,}")]
    private static partial Regex RepeatedSlashes();

    private readonly SemaphoreSlim _gate = new(1, 1);

    public string Root { get; } = root;

    public static void ApplyPending(string root, ILogger logger)
    {
        foreach (var marker in Files(Path.Combine(root, Removals)))
            Attempt(logger, Path.GetFileName(marker), () =>
            {
                DeleteDirectory(Path.Combine(root, Path.GetFileName(marker)));
                File.Delete(marker);
            });

        foreach (var staged in Directories(Path.Combine(root, Pending)))
            Attempt(logger, Path.GetFileName(staged), () =>
            {
                var target = Path.Combine(root, Path.GetFileName(staged));
                DeleteDirectory(target);
                Directory.Move(staged, target);
            });
    }

    public IReadOnlyList<PluginPackage> List()
    {
        var installed = loaded.Where(Uploaded).ToDictionary(p => p.Id);
        var pending = Directories(Path.Combine(Root, Pending)).ToDictionary(d => Path.GetFileName(d));
        var removed = Files(Path.Combine(Root, Removals)).Select(Path.GetFileName).ToHashSet();

        return
        [
            .. installed.Keys.Union(pending.Keys).Order(StringComparer.Ordinal).Select(id =>
                pending.TryGetValue(id, out var staged)
                    ? Package(id, Read(staged)?.Version, "pending-install", staged)
                    : Package(id, installed[id].Manifest?.Version,
                        removed.Contains(id) ? "pending-removal" : "installed", installed[id].Directory))
        ];
    }

    /// <summary>Checks a zip or nupkg and keeps it to be installed at the next start.</summary>
    /// <param name="zip">The package.</param>
    /// <param name="feed">The connection it was fetched through, if it came from a feed.</param>
    /// <param name="expected">The NuGet package id that was asked for.</param>
    /// <returns>The plugin's id, or why the package was refused.</returns>
    public async Task<(string? Id, string? Error)> AddAsync(
        Stream zip, CancellationToken cancellationToken, string? feed = null, string? expected = null)
    {
        await _gate.WaitAsync(cancellationToken);
        var work = Path.Combine(Root, $".upload-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(work);
            var file = Path.Combine(work, "package.zip");
            await using (var target = File.Create(file))
            {
                if (!await CopyAsync(zip, target, MaxUpload, cancellationToken))
                    return (null, "The package is larger than 50 MB.");
            }

            var content = Path.Combine(work, "content");
            var (package, refused) = await ExtractAsync(file, content, cancellationToken);
            if (refused is not null)
                return (null, refused);
            if (expected is not null && !string.Equals(package?.PackageId, expected, StringComparison.OrdinalIgnoreCase))
                return (null, $"The feed did not send {expected}.");

            var manifest = Read(content);
            if (PluginLoader.Check(manifest, content) is { } invalid)
                return (null, invalid);

            var id = manifest!.Id;
            if (loaded.Any(p => p.Id == id && !Uploaded(p)))
                return (null, $"{id} is built in and cannot be replaced.");

            var source = Path.Combine(content, SourceFile);
            File.Delete(source);
            if (package is not null)
            {
                // The package's version is the one a feed knows the plugin by.
                var json = JsonNode.Parse(await File.ReadAllTextAsync(
                    Path.Combine(content, PluginLoader.ManifestFile), cancellationToken))!.AsObject();
                var key = json.Select(p => p.Key)
                    .FirstOrDefault(k => k.Equals("version", StringComparison.OrdinalIgnoreCase)) ?? "version";
                json[key] = package.Version;
                await File.WriteAllTextAsync(Path.Combine(content, PluginLoader.ManifestFile), json.ToJsonString(),
                    cancellationToken);
                await File.WriteAllTextAsync(source,
                    JsonSerializer.Serialize(package with { Feed = feed }, JsonSerializerOptions.Web), cancellationToken);
            }

            var staged = Path.Combine(Root, Pending, id);
            DeleteDirectory(staged);
            Directory.CreateDirectory(Path.Combine(Root, Pending));
            Directory.Move(content, staged);
            var marker = Path.Combine(Root, Removals, id);
            if (File.Exists(marker))
                File.Delete(marker);

            return (id, null);
        }
        catch (InvalidDataException)
        {
            return (null, "That is not a zip file.");
        }
        catch (XmlException)
        {
            return (null, "The package's nuspec cannot be read.");
        }
        finally
        {
            DeleteDirectory(work);
            _gate.Release();
        }
    }

    /// <summary>Drops a waiting upload, or marks an installed plugin to be removed at the next start.</summary>
    public async Task<bool> RemoveAsync(string id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Only ids this class listed reach the file system.
            if (List().All(p => p.Id != id))
                return false;

            DeleteDirectory(Path.Combine(Root, Pending, id));
            if (loaded.Any(p => p.Id == id && Uploaded(p)))
            {
                Directory.CreateDirectory(Path.Combine(Root, Removals));
                await File.WriteAllBytesAsync(Path.Combine(Root, Removals, id), [], cancellationToken);
            }

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool Uploaded(LoadedPlugin plugin) =>
        Path.GetDirectoryName(Path.GetFullPath(plugin.Directory)) == Path.GetFullPath(Root);

    private static PluginPackage Package(string id, string? version, string state, string directory)
    {
        var file = Path.Combine(directory, SourceFile);
        var source = File.Exists(file)
            ? JsonSerializer.Deserialize<NuGetSource>(File.ReadAllText(file), JsonSerializerOptions.Web)
            : null;
        // A plugin that would not load has no manifest to say its version.
        return new PluginPackage(id, source?.Version ?? version, state, source?.PackageId, source?.Feed);
    }

    private sealed record NuGetSource(string PackageId, string Version, string? Feed = null);

    private static async Task<NuGetSource?> NuspecAsync(ZipArchiveEntry entry, CancellationToken cancellationToken)
    {
        if (entry.Length > 1024 * 1024)
            throw new XmlException();

        await using var stream = await entry.OpenAsync(cancellationToken);
        var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);
        var metadata = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "metadata");
        string? Value(string name) => metadata?.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();

        return Value("id") is { Length: > 0 } id && Value("version") is { Length: > 0 } version
            ? new NuGetSource(id, version)
            : throw new XmlException();
    }

    private static PluginManifest? Read(string directory)
    {
        try
        {
            var file = Path.Combine(directory, PluginLoader.ManifestFile);
            return File.Exists(file)
                ? JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(file), JsonSerializerOptions.Web)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<(NuGetSource? Package, string? Error)> ExtractAsync(
        string file, string target, CancellationToken cancellationToken)
    {
        await using var archive = await ZipFile.OpenReadAsync(file, cancellationToken);
        var entries = archive.Entries
            // NuGet on Linux doubles the slash after a PackagePath that ends in a backslash.
            .Select(e => (Entry: e, Name: RepeatedSlashes().Replace(e.FullName.Replace('\\', '/'), "/")))
            .Where(e => !e.Name.EndsWith('/'))
            .ToList();
        if (entries.Count > MaxFiles)
            return (null, "The package holds too many files.");

        // A nupkg keeps the plugin under one folder, beside NuGet's own files.
        NuGetSource? package = null;
        var prefix = "";
        if (entries.FirstOrDefault(e => !e.Name.Contains('/') && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
                .Entry is { } nuspec)
        {
            package = await NuspecAsync(nuspec, cancellationToken);
            prefix = NupkgContent;
            entries = [.. entries.Where(e => e.Name.StartsWith(prefix, StringComparison.Ordinal))];
            if (entries.All(e => e.Name != prefix + PluginLoader.ManifestFile))
                return (null, "The package has no homelens/plugin.json.");
        }
        // A zip of the folder, rather than of its contents, has everything one level down.
        else if (entries.All(e => e.Name != PluginLoader.ManifestFile))
        {
            var folder = entries.Select(e => e.Name)
                .FirstOrDefault(n => n.Split('/') is [_, PluginLoader.ManifestFile])?.Split('/')[0];
            if (folder is null || entries.Any(e => !e.Name.StartsWith(folder + "/", StringComparison.Ordinal)))
                return (null, "The package has no plugin.json at its top.");

            prefix = folder + "/";
        }

        var root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
        var remaining = MaxExtracted;
        foreach (var (entry, name) in entries)
        {
            var path = Path.GetFullPath(Path.Combine(root, name[prefix.Length..]));
            if (!path.StartsWith(root, StringComparison.Ordinal))
                return (null, "The package holds a path outside itself.");

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var source = await entry.OpenAsync(cancellationToken);
            await using var destination = File.Create(path);
            // The sizes a zip declares are not to be believed, so count what comes out.
            if (!await CopyAsync(source, destination, remaining, cancellationToken))
                return (null, "The package unpacks to more than 200 MB.");

            remaining -= destination.Length;
        }

        return (package, null);
    }

    private static async Task<bool> CopyAsync(Stream source, Stream target, long limit, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if ((total += read) > limit)
                return false;

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return true;
    }

    private static IEnumerable<string> Files(string directory) =>
        Directory.Exists(directory) ? Directory.GetFiles(directory) : [];

    private static IEnumerable<string> Directories(string directory) =>
        Directory.Exists(directory) ? Directory.GetDirectories(directory) : [];

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static void Attempt(ILogger logger, string plugin, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Plugin {PluginId} could not be changed", plugin);
        }
    }
}

public sealed record PluginPackage(string Id, string? Version, string State, string? PackageId = null, string? Feed = null);
