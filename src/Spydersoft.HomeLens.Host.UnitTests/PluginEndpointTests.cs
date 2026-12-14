using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

/// <summary>Against the clock package the build puts in artifacts/plugins.</summary>
public class PluginEndpointTests
{
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string _data = null!;

    [OneTimeSetUp]
    public void SetUp()
    {
        _data = Directory.CreateTempSubdirectory("homelens-data-").FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseEnvironment("Development").UseSetting("Data:Directory", _data));
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    [Test]
    public async Task Clock_is_listed_as_loaded()
    {
        var plugins = await _client.GetFromJsonAsync<JsonElement>("/api/v1/plugins");

        var clock = plugins.EnumerateArray().Single(p => p.GetProperty("id").GetString() == "clock");
        Assert.That(clock.GetProperty("status").GetString(), Is.EqualTo("loaded"));
    }

    /// <summary>Reads the event stream until a plugin's state matches.</summary>
    private async Task<JsonElement> StateAsync(string id, Func<JsonElement, bool> matches)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var response = await _client.GetAsync("/api/v1/events", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/event-stream"));

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        await foreach (var item in SseParser.Create(stream).EnumerateAsync(timeout.Token))
        {
            if (item.EventType != "plugin")
                continue;

            var state = JsonDocument.Parse(item.Data).RootElement;
            if (state.GetProperty("id").GetString() == id && matches(state))
                return state.Clone();
        }

        throw new AssertionException("The event stream ended.");
    }

    private static bool Hour24(JsonElement state, bool expected) =>
        state.GetProperty("data") is { ValueKind: JsonValueKind.Object } data &&
        data.GetProperty("hour24").GetBoolean() == expected;

    [Test]
    public async Task Saved_settings_reach_the_screens()
    {
        await StateAsync("clock", s => s.GetProperty("data").ValueKind == JsonValueKind.Object);

        var saved = await _client.PutAsJsonAsync("/api/v1/plugins/clock/settings", new { hour24 = false });

        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        await StateAsync("clock", s => Hour24(s, false));
    }

    [Test]
    public async Task Secrets_are_stored_encrypted_and_never_returned()
    {
        const string marker = "private-marker-123";
        var calendars = new[] { new { name = "Home", url = $"http://127.0.0.1:1/{marker}.ics" } };

        await _client.PutAsJsonAsync("/api/v1/plugins/calendar/settings", new { calendars });
        var described = await _client.GetStringAsync("/api/v1/plugins/calendar/settings");
        var state = await StateAsync("calendar", s => s.GetProperty("error").GetString()?.Contains("fetch") == true);

        using var scope = _factory.Services.CreateScope();
        await using var database = await scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<HomeLensDbContext>>().CreateDbContextAsync();
        var stored = await database.PluginSettings.SingleAsync(s => s.PluginId == "calendar");

        Assert.Multiple(() =>
        {
            Assert.That(described, Does.Not.Contain(marker).And.Contain("\"set\":true"));
            Assert.That(stored.Value, Does.Not.Contain(marker));
            Assert.That(state.GetRawText(), Does.Not.Contain(marker));
        });
    }

    [Test]
    public async Task A_form_can_keep_an_address_it_was_never_shown()
    {
        const string path = "/api/v1/plugins/calendar/settings";
        const string marker = "private-marker-456";
        await _client.PutAsJsonAsync(path,
            new { calendars = new[] { new { name = "Home", url = $"http://127.0.0.1:1/{marker}.ics" } } });

        var described = await _client.GetFromJsonAsync<JsonElement>(path);
        var shown = described.GetProperty("calendars")[0];
        var saved = await _client.PutAsJsonAsync(path,
            new { calendars = new[] { new { name = "Renamed", url = shown.GetProperty("url") } } });

        using var scope = _factory.Services.CreateScope();
        var plugin = scope.ServiceProvider.GetRequiredService<IReadOnlyList<LoadedPlugin>>().Single(p => p.Id == "calendar");
        var settings = await scope.ServiceProvider.GetRequiredService<PluginSettingsService>()
            .LoadAsync(plugin, CancellationToken.None);
        var kept = JsonSerializer.Serialize(settings, settings!.GetType(), JsonSerializerOptions.Web);

        Assert.Multiple(() =>
        {
            Assert.That(shown.GetRawText(), Does.Not.Contain(marker));
            Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(kept, Does.Contain(marker).And.Contain("Renamed"));
        });
    }

    [Test]
    public async Task The_form_is_described_from_the_settings_type()
    {
        var fields = await _client.GetFromJsonAsync<JsonElement>("/api/v1/plugins/calendar/settings/schema");

        var calendars = fields[0];
        Assert.Multiple(() =>
        {
            Assert.That(calendars.GetProperty("kind").GetString(), Is.EqualTo("list"));
            Assert.That(calendars.GetProperty("group").GetString(), Is.EqualTo("Calendars"));
            Assert.That(calendars.GetProperty("items")[1].GetProperty("secret").GetBoolean(), Is.True);
            Assert.That(calendars.GetProperty("items")[2].GetProperty("kind").GetString(), Is.EqualTo("color"));
        });
    }

    [TestCase("""{ "nope": 1 }""")]
    [TestCase("""{ "hour24": "often" }""")]
    public async Task Bad_settings_are_refused(string body)
    {
        var response = await _client.PutAsync("/api/v1/plugins/clock/settings",
            new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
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
    [TestCase("/api/v1/plugins/nope/settings")]
    public async Task Is_not_served(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
