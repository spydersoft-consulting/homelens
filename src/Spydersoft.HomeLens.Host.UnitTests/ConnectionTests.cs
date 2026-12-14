using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class ConnectionTests
{
    private const string Secret = "test-only-secret";

    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string _data = null!;

    [SetUp]
    public void SetUp()
    {
        _data = Directory.CreateTempSubdirectory("homelens-connections-").FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseSetting("Data:Directory", _data)
            .UseSetting("Admin:AllowAnonymous", "true"));
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    [Test]
    public async Task Saved_sources_and_sign_ins_become_connections_once()
    {
        var settings = _factory.Services.GetRequiredService<PluginSettingsService>();
        var connections = _factory.Services.GetRequiredService<ConnectionService>();
        var plugins = _factory.Services.GetRequiredService<IReadOnlyList<LoadedPlugin>>();
        var alerts = plugins.Single(p => p.Id == "alerts");
        var photos = plugins.Single(p => p.Id == "photos");

        // As they were stored before there were connections.
        await settings.SetHiddenAsync("alerts", "Sources",
            $$"""[{"name":"Metrics","url":"http://metrics.test","tenant":"t","token":"{{Secret}}"}]""", default);
        await settings.SetHiddenAsync("photos", "Url", "\"http://nas.test\"", default);
        await settings.SetHiddenAsync("photos", "Account", "\"frame\"", default);
        await settings.SetHiddenAsync("photos", "Password", $"\"{Secret}\"", default);

        await connections.MigrateAsync(NullLogger.Instance, default);
        await connections.MigrateAsync(NullLogger.Instance, default);

        var all = await connections.ListAsync(default);
        var sources = (await settings.ReadAsync("alerts", default))["Sources"]!.AsArray();
        var photo = await settings.ReadAsync("photos", default);
        var metrics = all.Single(c => c.Type == PluginConnection.WebApi);
        var nas = all.Single(c => c.Type == "synology");
        var used = await connections.ForAsync(await settings.LoadAsync(photos, default), default);
        var shown = await _client.GetStringAsync("/api/v1/connections");
        var refused = await _client.DeleteAsync($"/api/v1/connections/{nas.Id}");

        Assert.Multiple(() =>
        {
            Assert.That(metrics.Name, Is.EqualTo("Metrics"));
            Assert.That(metrics["token"], Is.EqualTo(Secret));
            Assert.That(metrics["tenant"], Is.EqualTo("t"));
            Assert.That(sources[0]!["connection"]!.ToString(), Is.EqualTo(metrics.Id));
            Assert.That(sources[0]!.AsObject().ContainsKey("token"), Is.False);
            Assert.That(sources[0]!["name"]!.ToString(), Is.EqualTo("Metrics"));
            Assert.That(nas["password"], Is.EqualTo(Secret));
            Assert.That(photo["Connection"]!.ToString(), Is.EqualTo(nas.Id));
            Assert.That(photo.ContainsKey("Password"), Is.False);
            Assert.That(used.Keys, Is.EqualTo(new[] { nas.Id }));
            Assert.That(shown, Does.Not.Contain(Secret));
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(alerts.Instance, Is.Not.Null);
        });
    }

    [Test]
    public async Task A_new_address_needs_the_secrets_again()
    {
        var added = await _client.PostAsJsonAsync("/api/v1/connections",
            new { type = "web-api", name = "Service", values = new { url = "http://one.test", token = Secret } });
        var id = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        async Task<HttpStatusCode> Change(object values) =>
            (await _client.PutAsJsonAsync($"/api/v1/connections/{id}", new { values })).StatusCode;

        var renamed = await Change(new { tenant = "t" });
        var moved = await Change(new { url = "http://two.test" });
        var again = await Change(new { url = "http://two.test", token = Secret });
        var unknown = await Change(new JsonObject { ["nope"] = 1 });

        Assert.Multiple(() =>
        {
            Assert.That(renamed, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(moved, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(again, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(unknown, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }
}
