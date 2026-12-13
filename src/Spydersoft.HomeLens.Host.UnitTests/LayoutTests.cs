using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

/// <summary>Layouts, and what a screen may do with a plugin.</summary>
public class LayoutTests
{
    private const string Password = "test-only-password";

    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private string _data = null!;

    private sealed class FakePlugin : IHomeLensPlugin, IPluginActions, IPluginDetails, IPluginFiles
    {
        public List<string> Actions { get; } = [];

        public TimeSpan RefreshInterval => TimeSpan.FromHours(1);

        public Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken) =>
            Task.FromResult<object?>(new { });

        public Task ActAsync(PluginContext context, string action, JsonElement arguments, CancellationToken cancellationToken)
        {
            if (action != "poke")
                throw new PluginConfigurationException("unknown action");

            Actions.Add(arguments.GetRawText());
            return Task.CompletedTask;
        }

        public Task<object?> DetailAsync(PluginContext context, string key, CancellationToken cancellationToken) =>
            Task.FromResult<object?>(key == "known" ? new { value = 7 } : null);

        public Task<PluginFile?> FileAsync(PluginContext context, string key, CancellationToken cancellationToken) =>
            Task.FromResult<PluginFile?>(new PluginFile([1, 2, 3], "image/png"));
    }

    private readonly FakePlugin _plugin = new();

    [SetUp]
    public async Task SetUp()
    {
        _plugin.Actions.Clear();
        _data = Directory.CreateTempSubdirectory("homelens-layout-").FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseEnvironment("Production")
                .UseSetting("Data:Directory", _data)
                .UseSetting("Admin:Password", Password)
                .ConfigureTestServices(services => services.AddSingleton<IReadOnlyList<LoadedPlugin>>(
                    [new LoadedPlugin { Id = "fake", Directory = _data, Instance = _plugin }])));
        _admin = _factory.CreateClient();
        await _admin.PostAsJsonAsync("/api/v1/auth/password", new { password = Password });
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    private async Task<(HttpClient Screen, string Id)> ScreenAsync()
    {
        var screen = _factory.CreateClient();
        var start = await (await screen.PostAsync("/api/v1/pairing", null)).Content.ReadFromJsonAsync<JsonElement>();
        await _admin.PostAsJsonAsync("/api/v1/devices/approve",
            new { code = start.GetProperty("code").GetString(), name = "Tablet" });
        var claimed = await (await screen.PostAsJsonAsync("/api/v1/pairing/claim",
            new { pollToken = start.GetProperty("pollToken").GetString() })).Content.ReadFromJsonAsync<JsonElement>();
        return (screen, claimed.GetProperty("device").GetProperty("id").GetString()!);
    }

    private static object Layout(string name, bool isDefault, int width = 4) => new
    {
        name,
        isDefault,
        tiles = new[] { new { plugin = "fake", widget = "fake", column = 1, row = 1, width, height = 2 } }
    };

    private async Task<string> SaveAsync(object layout) =>
        (await (await _admin.PostAsJsonAsync("/api/v1/layouts", layout)).Content.ReadFromJsonAsync<JsonElement>())
        .GetProperty("id").GetString()!;

    [Test]
    public async Task A_screen_gets_its_assigned_layout_else_the_default()
    {
        var (screen, id) = await ScreenAsync();
        Assert.That((await screen.GetAsync("/api/v1/layout")).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        await SaveAsync(Layout("Everywhere", true));
        var usual = await screen.GetFromJsonAsync<JsonElement>("/api/v1/layout");
        var own = await SaveAsync(Layout("Tablet", false));
        await _admin.PutAsJsonAsync($"/api/v1/devices/{id}", new { name = "Tablet", layoutId = own });
        var assigned = await screen.GetFromJsonAsync<JsonElement>("/api/v1/layout");

        Assert.Multiple(() =>
        {
            Assert.That(usual.GetProperty("name").GetString(), Is.EqualTo("Everywhere"));
            Assert.That(assigned.GetProperty("name").GetString(), Is.EqualTo("Tablet"));
        });
    }

    [Test]
    public async Task Only_one_layout_is_the_default()
    {
        await SaveAsync(Layout("First", true));
        await SaveAsync(Layout("Second", true));

        var all = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/layouts");

        Assert.That(all.EnumerateArray().Where(l => l.GetProperty("isDefault").GetBoolean())
            .Select(l => l.GetProperty("name").GetString()), Is.EqualTo(new[] { "Second" }));
    }

    [Test]
    public async Task A_widget_outside_the_grid_is_refused()
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/layouts", Layout("Wide", false, width: 13));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("""{ "format": "12-hour" }""", "clock", HttpStatusCode.OK)]
    [TestCase("""{ "nope": 1 }""", "clock", HttpStatusCode.BadRequest)]
    [TestCase("""{ "format": "12-hour" }""", "fake", HttpStatusCode.BadRequest)]
    public async Task Widget_options_have_to_be_ones_the_plugin_takes(string options, string plugin, HttpStatusCode expected)
    {
        using var factory = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddSingleton<IReadOnlyList<LoadedPlugin>>(
            [
                new LoadedPlugin { Id = "fake", Directory = _data, Instance = _plugin },
                new LoadedPlugin { Id = "clock", Directory = _data, Instance = new Plugin.Clock.ClockPlugin() }
            ])));
        var admin = factory.CreateClient();
        await admin.PostAsJsonAsync("/api/v1/auth/password", new { password = Password });

        var response = await admin.PostAsJsonAsync("/api/v1/layouts", new
        {
            name = "Options",
            tiles = new[]
            {
                new
                {
                    plugin, widget = plugin, column = 1, row = 1, width = 2, height = 2,
                    options = JsonSerializer.Deserialize<JsonElement>(options)
                }
            }
        });

        Assert.That(response.StatusCode, Is.EqualTo(expected));
    }

    [Test]
    public async Task A_screen_acts_only_once_allowed_to()
    {
        var (screen, id) = await ScreenAsync();
        var before = await screen.PostAsJsonAsync("/api/v1/plugins/fake/actions/poke", new { n = 1 });
        var detailBefore = await screen.GetAsync("/api/v1/plugins/fake/details/known");

        await _admin.PutAsJsonAsync($"/api/v1/devices/{id}", new { name = "Tablet", canInteract = true });
        var after = await screen.PostAsJsonAsync("/api/v1/plugins/fake/actions/poke", new { n = 2 });
        var detailAfter = await screen.GetAsync("/api/v1/plugins/fake/details/known");

        Assert.Multiple(() =>
        {
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(detailBefore.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(detailAfter.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(_plugin.Actions, Is.EqualTo(new[] { """{"n":2}""" }));
        });
    }

    [TestCase("/api/v1/plugins/fake/details/unknown", HttpStatusCode.NotFound)]
    [TestCase("/api/v1/plugins/other/details/known", HttpStatusCode.NotFound)]
    [TestCase("/api/v1/plugins/fake/files/a", HttpStatusCode.OK)]
    public async Task Details_and_files_answer(string path, HttpStatusCode expected)
    {
        Assert.That((await _admin.GetAsync(path)).StatusCode, Is.EqualTo(expected));
    }

    [Test]
    public async Task An_unknown_action_is_refused_with_the_reason()
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/plugins/fake/actions/nope", new { });

        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("unknown action"));
    }

    [Test]
    public async Task Files_need_a_screen()
    {
        var response = await _factory.CreateClient().GetAsync("/api/v1/plugins/fake/files/a");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
