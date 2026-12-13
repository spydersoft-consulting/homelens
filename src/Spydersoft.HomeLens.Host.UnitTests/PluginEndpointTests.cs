using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Spydersoft.HomeLens.Host.UnitTests;

/// <summary>Against the clock package the build puts in artifacts/plugins.</summary>
public class PluginEndpointTests
{
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void SetUp()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Clock_is_listed_as_loaded()
    {
        var plugins = await _client.GetFromJsonAsync<JsonElement>("/api/plugins");

        var clock = plugins.EnumerateArray().Single(p => p.GetProperty("id").GetString() == "clock");
        Assert.That(clock.GetProperty("status").GetString(), Is.EqualTo("loaded"));
    }

    [Test]
    public async Task Data_comes_from_the_plugin_assembly()
    {
        var data = await _client.GetFromJsonAsync<JsonElement>("/api/plugins/clock/data");

        Assert.That(data.GetProperty("hour24").GetBoolean(), Is.True);
    }

    [TestCase("/plugins/clock/web/mf-manifest.json")]
    [TestCase("/plugins/clock/web/remoteEntry.js")]
    public async Task Remote_is_served(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("/plugins/clock/server/Spydersoft.HomeLens.Plugin.Clock.dll")]
    [TestCase("/plugins/clock/plugin.json")]
    [TestCase("/plugins/clock/web/..%2fserver/Spydersoft.HomeLens.Plugin.Clock.dll")]
    [TestCase("/plugins/clock/web/nope.js")]
    [TestCase("/api/plugins/nope/data")]
    public async Task Is_not_served(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
