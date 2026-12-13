using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Spydersoft.HomeLens.Data;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class AuthTests
{
    private const string Password = "test-only-password";

    private WebApplicationFactory<Program> _factory = null!;
    private string _data = null!;

    [SetUp]
    public void SetUp()
    {
        _data = Directory.CreateTempSubdirectory("homelens-auth-").FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseEnvironment("Production")
                .UseSetting("Data:Directory", _data)
                .UseSetting("Plugins:Directory", _data)
                .UseSetting("Admin:Password", Password));
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/password", new { password });

    private async Task<HttpClient> AdminAsync()
    {
        var admin = _factory.CreateClient();
        Assert.That((await SignInAsync(admin, Password)).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        return admin;
    }

    private static async Task<(string Code, string PollToken)> StartPairingAsync(HttpClient screen)
    {
        var start = await (await screen.PostAsync("/api/v1/pairing", null)).Content.ReadFromJsonAsync<JsonElement>();
        return (start.GetProperty("code").GetString()!, start.GetProperty("pollToken").GetString()!);
    }

    private static Task<HttpResponseMessage> ClaimAsync(HttpClient screen, string pollToken) =>
        screen.PostAsJsonAsync("/api/v1/pairing/claim", new { pollToken });

    private static Task<HttpResponseMessage> ApproveAsync(HttpClient admin, string code) =>
        admin.PostAsJsonAsync("/api/v1/devices/approve", new { code, name = "Office TV", profile = "4k30" });

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, HttpCompletionOption.ResponseHeadersRead);
        return response.StatusCode;
    }

    [TestCase("/api/v1/plugins")]
    [TestCase("/api/v1/events")]
    [TestCase("/api/v1/devices")]
    [TestCase("/api/v1/plugins/clock/settings")]
    public async Task Anonymous_is_refused(string path)
    {
        Assert.That(await StatusAsync(_factory.CreateClient(), path), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task A_wrong_password_does_not_sign_in()
    {
        var client = _factory.CreateClient();

        var response = await SignInAsync(client, "nope");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await StatusAsync(client, "/api/v1/devices"), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task An_approved_screen_can_read_but_not_administer()
    {
        var admin = await AdminAsync();
        var screen = _factory.CreateClient();
        var (code, pollToken) = await StartPairingAsync(screen);
        Assert.That((await ClaimAsync(screen, pollToken)).StatusCode, Is.EqualTo(HttpStatusCode.Accepted));

        Assert.That((await ApproveAsync(admin, code.ToLowerInvariant())).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var claimed = await (await ClaimAsync(screen, pollToken)).Content.ReadFromJsonAsync<JsonElement>();

        var bearer = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        bearer.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", claimed.GetProperty("token").GetString());
        var session = await screen.GetFromJsonAsync<JsonElement>("/api/v1/session");

        Assert.Multiple(async () =>
        {
            Assert.That(await StatusAsync(screen, "/api/v1/plugins"), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await StatusAsync(bearer, "/api/v1/plugins"), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await StatusAsync(screen, "/api/v1/devices"), Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(await StatusAsync(screen, "/api/v1/plugins/clock/settings"),
                Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(session.GetProperty("admin").GetBoolean(), Is.False);
            Assert.That(session.GetProperty("device").GetProperty("name").GetString(), Is.EqualTo("Office TV"));
            // The result is collected once.
            Assert.That((await ClaimAsync(screen, pollToken)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task A_revoked_screen_is_refused()
    {
        var admin = await AdminAsync();
        var screen = _factory.CreateClient();
        var (code, pollToken) = await StartPairingAsync(screen);
        await ApproveAsync(admin, code);
        await ClaimAsync(screen, pollToken);
        var devices = await admin.GetFromJsonAsync<JsonElement>("/api/v1/devices");

        var removed = await admin.DeleteAsync($"/api/v1/devices/{devices[0].GetProperty("id").GetString()}");

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await StatusAsync(screen, "/api/v1/plugins"), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task An_unknown_code_is_not_approved()
    {
        var admin = await AdminAsync();

        var response = await ApproveAsync(admin, "ZZZZZZ");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Signing_out_ends_the_session()
    {
        var admin = await AdminAsync();

        await admin.PostAsync("/api/v1/auth/logout", null);

        Assert.That(await StatusAsync(admin, "/api/v1/devices"), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Cookie_keys_are_stored_encrypted()
    {
        await AdminAsync();

        await using var database = await _factory.Services
            .GetRequiredService<IDbContextFactory<HomeLensDbContext>>().CreateDbContextAsync();
        var keys = await database.DataProtectionKeys.Select(k => k.Xml!).ToListAsync();

        Assert.That(keys, Is.Not.Empty.And.All.Contains("protectedKey").And.All.Not.Contains("<masterKey"));
    }
}
