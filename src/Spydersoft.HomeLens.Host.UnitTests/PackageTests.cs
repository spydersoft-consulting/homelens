using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class PackageTests
{
    private const string Manifest =
        """{ "id": "extra", "name": "Extra", "version": "2.0.0", "contractVersion": 1, "assembly": "server/extra.dll", "widgets": [] }""";

    private string _data = null!;

    [SetUp]
    public void SetUp() => _data = Directory.CreateTempSubdirectory("homelens-packages-").FullName;

    [TearDown]
    public void TearDown()
    {
        // Pooled connections keep the database file open.
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (UnauthorizedAccessException)
        {
            // Windows keeps a loaded plugin assembly locked until the test process ends.
        }
    }

    private WebApplicationFactory<Program> Start(params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development").UseSetting("Data:Directory", _data)
                .UseSetting("Plugins:Directory", Path.Combine(_data, "built-in"));
            foreach (var (key, value) in settings)
                b.UseSetting(key, value);
        });

    private static ByteArrayContent Zip(params (string Name, string Content)[] files)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        var body = new ByteArrayContent(buffer.ToArray());
        body.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        return body;
    }

    private static async Task<string[]> States(HttpClient client)
    {
        var list = await client.GetFromJsonAsync<JsonObject>("/api/v1/plugins/packages");
        return [.. list!["packages"]!.AsArray().Select(p => $"{p!["id"]} {p["state"]}")];
    }

    [TestCase("")]
    [TestCase("extra/")]
    public async Task An_upload_is_installed_at_the_next_start_and_can_be_removed(string folder)
    {
        using (var app = Start())
        {
            var client = app.CreateClient();

            var response = await client.PostAsync("/api/v1/plugins/packages",
                Zip((folder + "plugin.json", Manifest), (folder + "server/extra.dll", "x")));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await States(client), Is.EqualTo(new[] { "extra pending-install" }));
        }

        using (var app = Start())
        {
            var client = app.CreateClient();

            Assert.That(await States(client), Is.EqualTo(new[] { "extra installed" }));
            Assert.That((await client.DeleteAsync("/api/v1/plugins/packages/extra")).IsSuccessStatusCode);
            Assert.That(await States(client), Is.EqualTo(new[] { "extra pending-removal" }));
        }

        using (var app = Start())
            Assert.That(await States(app.CreateClient()), Is.Empty);
    }

    [Test]
    public async Task The_sample_package_installs_and_loads()
    {
        var zip = new ByteArrayContent(await File.ReadAllBytesAsync(Path.Combine(
            TestContext.CurrentContext.TestDirectory, "../../../../../artifacts/packages/countdown.zip")));
        zip.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        using (var app = Start())
            Assert.That((await app.CreateClient().PostAsync("/api/v1/plugins/packages", zip)).IsSuccessStatusCode);

        using var restarted = Start();
        var plugin = (await restarted.CreateClient().GetFromJsonAsync<JsonArray>("/api/v1/plugins"))!.Single()!;

        Assert.Multiple(() =>
        {
            Assert.That(plugin["status"]!.GetValue<string>(), Is.EqualTo("loaded"));
            Assert.That(plugin["widgets"]![0]!["kind"]!.GetValue<string>(), Is.EqualTo("list"));
        });
    }

    [TestCase("readme.txt", "hello", "no plugin.json")]
    [TestCase("plugin.json", """{ "id": "../up" }""", "id must be")]
    public async Task A_bad_package_is_refused(string name, string content, string error)
    {
        using var app = Start();

        var response = await app.CreateClient().PostAsync("/api/v1/plugins/packages", Zip((name, content)));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain(error));
    }

    [Test]
    public async Task A_path_outside_the_package_is_refused()
    {
        using var app = Start();

        var response = await app.CreateClient().PostAsync("/api/v1/plugins/packages",
            Zip(("plugin.json", Manifest), ("../../escaped.txt", "x")));

        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("outside itself"));
        Assert.That(Directory.GetFiles(_data, "escaped.txt", SearchOption.AllDirectories), Is.Empty);
    }

    [Test]
    public async Task A_built_in_plugin_cannot_be_replaced()
    {
        var builtIn = Directory.CreateDirectory(Path.Combine(_data, "built-in", "extra")).FullName;
        File.WriteAllText(Path.Combine(builtIn, "plugin.json"), Manifest);
        using var app = Start();

        var response = await app.CreateClient().PostAsync("/api/v1/plugins/packages",
            Zip(("plugin.json", Manifest), ("server/extra.dll", "x")));

        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("built in"));
    }

    [Test]
    public async Task Uploads_can_be_turned_off_and_need_the_zip_content_type()
    {
        using var off = Start(("Plugins:AllowUpload", "false"));
        using var on = Start();

        var refused = await off.CreateClient().PostAsync("/api/v1/plugins/packages", Zip(("plugin.json", Manifest)));
        var form = await on.CreateClient().PostAsync("/api/v1/plugins/packages", new StringContent("x"));

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(form.StatusCode, Is.EqualTo(HttpStatusCode.UnsupportedMediaType));
        });
    }

    [Test]
    public async Task A_remote_on_its_own_address_replaces_the_packaged_one()
    {
        var builtIn = Directory.CreateDirectory(Path.Combine(_data, "built-in", "extra")).FullName;
        File.WriteAllText(Path.Combine(builtIn, "plugin.json"), Manifest);
        using var app = Start(("Plugins:Remotes:extra", "https://widgets.example.com/extra/mf-manifest.json"));

        var plugins = await app.CreateClient().GetFromJsonAsync<JsonArray>("/api/v1/plugins");

        // A plugin that did not load has no entry, wherever its remote is.
        Assert.That(plugins!.Single()!["remoteOrigin"]!.GetValue<string>(), Is.EqualTo("https://widgets.example.com"));
    }

    [Test]
    public void An_add_on_takes_the_supervisor_connection_and_the_password_option()
    {
        var options = Path.Combine(_data, "options.json");
        File.WriteAllText(options, """{ "admin_password": "from-options" }""");

        var settings = HomeAssistantAddOn.Settings("supervisor-token", options);

        Assert.Multiple(() =>
        {
            Assert.That(settings["HomeAssistant:Url"], Is.EqualTo("http://supervisor/core"));
            Assert.That(settings["Admin:Password"], Is.EqualTo("from-options"));
            Assert.That(HomeAssistantAddOn.Settings(null, options), Is.Empty);
        });
    }
}
