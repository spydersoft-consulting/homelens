using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Spydersoft.HomeLens.Host.Screens;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class ScreenTests
{
    private const string Password = "test-only-password";

    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private string _data = null!;

    [SetUp]
    public async Task SetUp()
    {
        _data = Directory.CreateTempSubdirectory("homelens-screens-").FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseEnvironment("Production").UseSetting("Data:Directory", _data).UseSetting("Admin:Password", Password));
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

    private async Task<HttpResponseMessage> PostAsync(HttpClient client, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/notices")
        {
            Content = JsonContent.Create(new { title = "Door" })
        };
        if (key is not null)
            request.Headers.Add(ScreenEndpoints.KeyHeader, key);
        return await client.SendAsync(request);
    }

    [Test]
    public async Task An_automation_needs_the_key_to_post()
    {
        var anonymous = _factory.CreateClient();
        var before = await PostAsync(anonymous, null);
        var created = await (await _admin.PostAsync("/api/v1/event-key", null)).Content.ReadFromJsonAsync<JsonElement>();
        var wrong = await PostAsync(anonymous, "wrong");
        var right = await PostAsync(anonymous, created.GetProperty("key").GetString());
        var byAdmin = await PostAsync(_admin, null);

        Assert.Multiple(() =>
        {
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(wrong.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(right.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(byAdmin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public void A_notice_reaches_only_its_screen_and_replaces_its_own_key()
    {
        var hub = _factory.Services.GetRequiredService<ScreenHub>();
        var screen = Guid.NewGuid();
        Notice Make(string title, Guid? to, string? key) => new(
            Guid.NewGuid(), title, null, "info", DateTimeOffset.UtcNow.AddMinutes(1), null, null, to, key);

        hub.Post(Make("old", screen, "k"));
        hub.Post(Make("new", screen, "k"));
        hub.Post(Make("all", null, null));
        hub.Sleep(screen, true);
        hub.Sleep(null, false);

        Assert.Multiple(() =>
        {
            Assert.That(hub.State(screen).Notices.Select(n => n.Title), Is.EqualTo(new[] { "new", "all" }));
            Assert.That(hub.State(Guid.NewGuid()).Notices.Select(n => n.Title), Is.EqualTo(new[] { "all" }));
            Assert.That(hub.State(screen).Asleep, Is.False);
        });
    }
}
