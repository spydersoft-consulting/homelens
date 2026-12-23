using System.Net;
using System.Net.WebSockets;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Plugin.Home;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class HomeAssistantTests
{
    private sealed class Server : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests.Add($"{request.Method} {request.RequestUri} {request.Headers.Authorization?.Parameter}");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """[{"entity_id":"light.hall","state":"on","attributes":{"friendly_name":"Hall"}}]""",
                    Encoding.UTF8, "application/json")
            });
        }
    }

    [Test]
    public async Task The_token_is_kept_and_never_follows_a_new_address()
    {
        const string token = "test-only-token";
        var data = Directory.CreateTempSubdirectory("homelens-ha-").FullName;
        var server = new Server();
        Uri? asked = null;
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
                .UseSetting("Data:Directory", data)
                .UseSetting("Admin:AllowAnonymous", "true")
                .ConfigureServices(s => s
                    .AddKeyedSingleton(nameof(HomeAssistantService), new HttpClient(server))
                    .AddSingleton<HomeAssistantSocket>((uri, _) =>
                    {
                        asked = uri;
                        return Task.FromResult<WebSocket>(new Registry(
                            """{"type":"auth_required"}""",
                            """{"type":"auth_ok"}""",
                            """{"id":1,"type":"result","result":[{"area_id":"hall","name":"Hallway"}]}""",
                            """{"id":2,"type":"result","result":[{"id":"d1","area_id":"hall"}]}""",
                            """{"id":3,"type":"result","result":[{"entity_id":"light.hall","device_id":"d1","entity_category":"diagnostic"}]}"""));
                    })));
            var client = factory.CreateClient();

            var added = await client.PostAsJsonAsync("/api/v1/connections",
                new { type = "home-assistant", name = "House", values = new { url = "http://ha.test:8123", token } });
            var id = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
            var entities = await client.GetStringAsync("/api/v1/home-assistant/entities");
            var moved = await client.PutAsJsonAsync($"/api/v1/connections/{id}",
                new { values = new { url = "http://elsewhere.test" } });
            var shown = await client.GetStringAsync("/api/v1/connections");

            Assert.Multiple(() =>
            {
                Assert.That(entities, Does.Contain("light.hall").And.Contain("\"room\":\"Hallway\",\"minor\":true"));
                Assert.That(asked, Is.EqualTo(new Uri("ws://ha.test:8123/api/websocket")));
                Assert.That(server.Requests[0], Is.EqualTo($"GET http://ha.test:8123/api/states {token}"));
                Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(shown, Does.Not.Contain(token).And.Contain("\"token\":{\"set\":true}"));
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(data, recursive: true);
        }
    }

    private sealed class Registry(params string[] messages) : WebSocket
    {
        private readonly Queue<string> _messages = new(messages);

        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override WebSocketState State => WebSocketState.Open;
        public override string? SubProtocol => null;

        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken token)
        {
            var count = Encoding.UTF8.GetBytes(_messages.Dequeue(), buffer);
            return Task.FromResult(new WebSocketReceiveResult(count, WebSocketMessageType.Text, true));
        }

        public override Task SendAsync(
            ArraySegment<byte> buffer, WebSocketMessageType type, bool end, CancellationToken token) => Task.CompletedTask;

        public override void Abort() { }
        public override void Dispose() { }

        public override Task CloseAsync(WebSocketCloseStatus status, string? description, CancellationToken token) =>
            Task.CompletedTask;

        public override Task CloseOutputAsync(WebSocketCloseStatus status, string? description, CancellationToken token) =>
            Task.CompletedTask;
    }

    private sealed class House : IHomeAssistant
    {
        public List<string> Calls { get; } = [];

        public Task<IReadOnlyList<HomeAssistantState>> StatesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HomeAssistantState>>([]);

        public Task CallAsync(string domain, string service, string entityId, CancellationToken cancellationToken)
        {
            Calls.Add($"{domain}.{service} {entityId}");
            return Task.CompletedTask;
        }
    }

    [TestCase("light.hall", true)]
    [TestCase("lock.door", false)]
    [TestCase("light.not-chosen", false)]
    public async Task A_screen_switches_only_chosen_harmless_things(string entity, bool allowed)
    {
        var house = new House();
        var settings = new HomeSettings { Entities = [new() { Entity = "light.hall" }, new() { Entity = "lock.door" }] };
        var context = new PluginContext(NullLogger.Instance, TimeProvider.System, new HttpClient(), settings)
        {
            HomeAssistant = house
        };

        try
        {
            await new HomePlugin().ActAsync(context, "toggle", JsonSerializer.SerializeToElement(new { entity }), default);
        }
        catch (PluginConfigurationException)
        {
        }

        Assert.That(house.Calls, Is.EqualTo(allowed ? ["light.toggle light.hall"] : Array.Empty<string>()));
    }

    [Test]
    public async Task A_widget_adds_entities_of_its_own()
    {
        var house = new House();
        var settings = new HomeSettings { Entities = [new() { Entity = "light.hall" }] };
        var widget = new HomeWidgetOptions
        {
            Entities = [new() { Entity = "light.hall" }, new() { Entity = "switch.kettle" }]
        };
        var context = new PluginContext(NullLogger.Instance, TimeProvider.System, new HttpClient(), settings)
        {
            HomeAssistant = house,
            WidgetOptions = [widget]
        };

        var data = (HomeData)(await new HomePlugin().FetchAsync(context, default))!;
        await new HomePlugin().ActAsync(
            context, "toggle", JsonSerializer.SerializeToElement(new { entity = "switch.kettle" }), default);

        Assert.Multiple(() =>
        {
            Assert.That(data.Items.Select(i => (i.Id, i.Shared)),
                Is.EqualTo(new[] { ("light.hall", true), ("switch.kettle", false) }));
            Assert.That(house.Calls, Is.EqualTo(new[] { "switch.toggle switch.kettle" }));
        });
    }

    [TestCase("lock.front", "unlocked", null, "Security", "Unlocked", true)]
    [TestCase("person.someone", "not_home", null, "Presence", "Away", false)]
    [TestCase("binary_sensor.back", "on", """{"device_class":"door"}""", "Security", "Open", true)]
    public void Describes_an_entity(string id, string state, string? attributes, string group, string value, bool active)
    {
        var item = HomePlugin.ToItem(
            new HomeAssistantState(id, state, JsonSerializer.Deserialize<JsonElement>(attributes ?? "{}")), null);

        Assert.That((item.Group, item.Value, item.Active), Is.EqualTo((group, value, active)));
    }
}
