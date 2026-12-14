using System.IO.Compression;
using System.Text.Json;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>
/// Plugins added from the administration page, one folder per id. Additions and removals wait in <c>.pending</c> and
/// <c>.remove</c> until the next start, so nothing a running plugin has open is touched.
/// </summary>
public sealed class PluginPackages(string root, IReadOnlyList<LoadedPlugin> loaded)
{
    public const long MaxUpload = 50 * 1024 * 1024;
    private const long MaxExtracted = 200 * 1024 * 1024;
    private const int MaxFiles = 2000;

    private const string Pending = ".pending";
    private const string Removals = ".remove";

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
        var installed = loaded.Where(Uploaded).ToDictionary(p => p.Id, p => p.Manifest?.Version);
        var pending = Directories(Path.Combine(Root, Pending))
            .ToDictionary(d => Path.GetFileName(d), d => Read(d)?.Version);
        var removed = Files(Path.Combine(Root, Removals)).Select(Path.GetFileName).ToHashSet();

        return
        [
            .. installed.Keys.Union(pending.Keys).Order(StringComparer.Ordinal).Select(id =>
                pending.TryGetValue(id, out var version) ? new PluginPackage(id, version, "pending-install")
                : new PluginPackage(id, installed[id], removed.Contains(id) ? "pending-removal" : "installed"))
        ];
    }

    /// <summary>Checks a zip and keeps it to be installed at the next start.</summary>
    /// <returns>The plugin's id, or why the package was refused.</returns>
    public async Task<(string? Id, string? Error)> AddAsync(Stream zip, CancellationToken cancellationToken)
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
            if (await ExtractAsync(file, content, cancellationToken) is { } refused)
                return (null, refused);

            var manifest = Read(content);
            if (PluginLoader.Check(manifest, content) is { } invalid)
                return (null, invalid);

            var id = manifest!.Id;
            if (loaded.Any(p => p.Id == id && !Uploaded(p)))
                return (null, $"{id} is built in and cannot be replaced.");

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

    private static async Task<string?> ExtractAsync(string file, string target, CancellationToken cancellationToken)
    {
        await using var archive = await ZipFile.OpenReadAsync(file, cancellationToken);
        var entries = archive.Entries
            .Select(e => (Entry: e, Name: e.FullName.Replace('\\', '/')))
            .Where(e => !e.Name.EndsWith('/'))
            .ToList();
        if (entries.Count > MaxFiles)
            return "The package holds too many files.";

        // A zip of the folder, rather than of its contents, has everything one level down.
        var prefix = "";
        if (entries.All(e => e.Name != PluginLoader.ManifestFile))
        {
            var folder = entries.Select(e => e.Name)
                .FirstOrDefault(n => n.Split('/') is [_, PluginLoader.ManifestFile])?.Split('/')[0];
            if (folder is null || entries.Any(e => !e.Name.StartsWith(folder + "/", StringComparison.Ordinal)))
                return "The package has no plugin.json at its top.";

            prefix = folder + "/";
        }

        var root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
        var remaining = MaxExtracted;
        foreach (var (entry, name) in entries)
        {
            var path = Path.GetFullPath(Path.Combine(root, name[prefix.Length..]));
            if (!path.StartsWith(root, StringComparison.Ordinal))
                return "The package holds a path outside itself.";

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var source = await entry.OpenAsync(cancellationToken);
            await using var destination = File.Create(path);
            // The sizes a zip declares are not to be believed, so count what comes out.
            if (!await CopyAsync(source, destination, remaining, cancellationToken))
                return "The package unpacks to more than 200 MB.";

            remaining -= destination.Length;
        }

        return null;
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

public sealed record PluginPackage(string Id, string? Version, string State);
