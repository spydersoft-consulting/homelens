using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Spydersoft.HomeLens.Host.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class PluginFeedTests
{
    private const string Token = "test-only-token";

    private string _data = null!;

    [SetUp]
    public void SetUp() => _data = Directory.CreateTempSubdirectory("homelens-feeds-").FullName;

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    private WebApplicationFactory<Program> Start(Feed feed, bool uploads = true) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Data:Directory", _data)
            .UseSetting("Plugins:Directory", Path.Combine(_data, "built-in"))
            .UseSetting("Plugins:AllowUpload", uploads.ToString())
            .ConfigureServices(s => s.AddKeyedSingleton(nameof(PluginFeeds), new HttpClient(feed))));

    private static async Task<string> AddFeed(HttpClient client)
    {
        var added = await client.PostAsJsonAsync("/api/v1/connections", new
        {
            type = "nuget-feed",
            name = "Mine",
            values = new { url = "https://feed.test/v3/index.json", token = Token }
        });
        return (await added.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();
    }

    private static Task<HttpResponseMessage> Install(HttpClient client, string feed, string package = "Acme.Extra") =>
        client.PostAsJsonAsync("/api/v1/plugins/packages/install", new { feed, package, version = "1.2.0" });

    [Test]
    public async Task A_plugin_is_found_on_a_feed_and_installed_at_the_packages_version()
    {
        var feed = new Feed();
        string id;
        using (var app = Start(feed))
        {
            var client = app.CreateClient();
            id = await AddFeed(client);

            var found = await client.GetStringAsync($"/api/v1/plugins/packages/available?feed={id}");
            var versions = await client.GetStringAsync(
                $"/api/v1/plugins/packages/versions?feed={id}&package=Acme.Extra");
            var installed = await Install(client, id);

            Assert.Multiple(() =>
            {
                Assert.That(found, Does.Contain("Acme.Extra").And.Contain("acme").And.Not.Contain("Unrelated"));
                Assert.That(versions, Does.Contain("""["1.0.0","1.2.0"]"""));
                Assert.That(installed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            });
        }

        using var restarted = Start(feed);
        var list = await restarted.CreateClient().GetFromJsonAsync<JsonObject>("/api/v1/plugins/packages");
        var package = list!["packages"]!.AsArray().Single()!;

        Assert.Multiple(() =>
        {
            Assert.That(package["version"]!.GetValue<string>(), Is.EqualTo("1.2.0"));
            Assert.That(package["packageId"]!.GetValue<string>(), Is.EqualTo("Acme.Extra"));
            Assert.That(package["feed"]!.GetValue<string>(), Is.EqualTo(id));
            // The download is on another host, which gets no token.
            Assert.That(feed.Asked.Where(a => a.Token).Select(a => a.Host).Distinct(), Is.EqualTo(new[] { "feed.test" }));
            Assert.That(feed.Asked.Select(a => a.Host), Does.Contain("files.test"));
        });
    }

    [Test]
    public async Task A_feed_that_cannot_search_by_tag_is_listed_and_filtered()
    {
        using var app = Start(new Feed { SearchesTags = false });
        var client = app.CreateClient();

        var found = await client.GetStringAsync(
            $"/api/v1/plugins/packages/available?feed={await AddFeed(client)}");

        Assert.That(found, Does.Contain("Acme.Extra").And.Not.Contain("Unrelated"));
    }

    [Test]
    public async Task A_package_with_doubled_slashes_is_installed()
    {
        using var app = Start(new Feed { Folder = "homelens//" });
        var client = app.CreateClient();

        var response = await Install(client, await AddFeed(client));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task A_package_other_than_the_one_asked_for_is_refused()
    {
        using var app = Start(new Feed());
        var client = app.CreateClient();

        var response = await Install(client, await AddFeed(client), "Acme.Other");

        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("did not send"));
    }

    [Test]
    public async Task Turning_off_uploads_turns_off_installing()
    {
        using var app = Start(new Feed(), uploads: false);
        var client = app.CreateClient();

        var response = await Install(client, await AddFeed(client));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    private sealed class Feed : HttpMessageHandler
    {
        public List<(string Host, bool Token)> Asked { get; } = [];

        public string Folder { get; init; } = "homelens/";

        public bool SearchesTags { get; init; } = true;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var address = request.RequestUri!;
            Asked.Add((address.Host, request.Headers.Authorization is not null));
            HttpContent content = address.AbsolutePath switch
            {
                "/v3/index.json" => Json("""
                    { "resources": [
                      { "@id": "https://feed.test/query", "@type": "SearchQueryService/3.5.0" },
                      { "@id": "https://files.test/flat/", "@type": "PackageBaseAddress/3.0.0" } ] }
                    """),
                "/query" when !SearchesTags && !address.Query.Contains("q=&") => Json("""{ "data": [] }"""),
                "/query" => Json("""
                    { "data": [
                      { "id": "Acme.Extra", "version": "1.2.0", "owners": ["acme"], "tags": ["homelens-plugin"] },
                      { "id": "Unrelated", "version": "1.0.0", "tags": ["other"] } ] }
                    """),
                var path when path.EndsWith("/index.json") => Json("""{ "versions": ["1.0.0", "1.2.0"] }"""),
                _ => Nupkg()
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }

        private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

        private ByteArrayContent Nupkg()
        {
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            {
                Add(zip, "Acme.Extra.nuspec",
                    "<package><metadata><id>Acme.Extra</id><version>1.2.0</version></metadata></package>");
                Add(zip, Folder + "plugin.json",
                    """{ "id": "extra", "name": "Extra", "version": "0.0.1", "contractVersion": 1, "assembly": "server/extra.dll", "widgets": [] }""");
                Add(zip, Folder + "server/extra.dll", "x");
            }

            return new ByteArrayContent(buffer.ToArray());
        }

        private static void Add(ZipArchive zip, string name, string content)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(content);
        }
    }
}
