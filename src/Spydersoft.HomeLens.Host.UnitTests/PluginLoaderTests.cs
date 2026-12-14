using Microsoft.Extensions.Logging.Abstractions;
using Spydersoft.HomeLens.Host.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class PluginLoaderTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("homelens-plugins-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    private void Add(string folder, string manifest)
    {
        Directory.CreateDirectory(Path.Combine(_root, folder));
        File.WriteAllText(Path.Combine(_root, folder, "plugin.json"), manifest);
    }

    private static string Manifest(string id, int contract = 1, string assembly = "server/missing.dll") =>
        $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "contractVersion": {{contract}}, "assembly": "{{assembly}}", "widgets": [] }""";

    private IReadOnlyList<LoadedPlugin> Load(params string[] disabled) =>
        PluginLoader.Load([_root], disabled.ToHashSet(), NullLoggerFactory.Instance);

    [TestCase("not json", "plugin.json is not valid")]
    [TestCase("""{ "id": "Bad Id" }""", "id must be")]
    public void Unreadable_manifest_is_reported(string manifest, string error)
    {
        Add("broken", manifest);

        var plugin = Load().Single();

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Instance, Is.Null);
            Assert.That(plugin.Error, Does.Contain(error));
        });
    }

    [TestCase(2, "server/missing.dll", "contract version 2")]
    [TestCase(1, "server/missing.dll", "assembly file not found")]
    [TestCase(1, "../outside.dll", "inside the plugin folder")]
    public void Unusable_plugin_is_reported(int contract, string assembly, string error)
    {
        Add("broken", Manifest("broken", contract, assembly));

        Assert.That(Load().Single().Error, Does.Contain(error));
    }

    [Test]
    public void Corrupt_assembly_does_not_stop_the_others_or_leak_paths()
    {
        Add("a", Manifest("a", assembly: "a.dll"));
        File.WriteAllText(Path.Combine(_root, "a", "a.dll"), "not an assembly");
        Add("b", Manifest("b"));

        var plugins = Load();

        Assert.Multiple(() =>
        {
            Assert.That(plugins.Select(p => p.Id), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(plugins[0].Error, Does.Contain("failed to load").And.Not.Contain(_root));
        });
    }

    [TestCase("""{ "id": "w" }""")]
    [TestCase("""{ "id": "w", "kind": "chart" }""")]
    public void A_widget_needs_something_to_draw_it(string widget)
    {
        Add("broken", Manifest("broken").Replace("\"widgets\": []", $"\"widgets\": [{widget}]"));

        Assert.That(Load().Single().Error, Does.Contain("each widget needs"));
    }

    [Test]
    public void Duplicate_id_is_loaded_once()
    {
        Add("one", Manifest("same"));
        Add("two", Manifest("same"));

        Assert.That(Load(), Has.Count.EqualTo(1));
    }

    [Test]
    public void Disabled_plugin_is_not_loaded()
    {
        Add("off", Manifest("off"));

        var plugin = Load("off").Single();

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Disabled, Is.True);
            Assert.That(plugin.Error, Is.Null);
        });
    }

    [Test]
    public void Missing_directory_gives_no_plugins()
    {
        var plugins = PluginLoader.Load([Path.Combine(_root, "nope")], new HashSet<string>(), NullLoggerFactory.Instance);

        Assert.That(plugins, Is.Empty);
    }
}
