using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Spydersoft.HomeLens.Host.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class OpenIdConnectionTests
{
    private string _data = null!;

    [SetUp]
    public void SetUp() => _data = Directory.CreateTempSubdirectory("homelens-oidc-").FullName;

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    private WebApplicationFactory<Program> Start(SignIn server) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Data:Directory", _data)
            .UseSetting("Plugins:Directory", Path.Combine(_data, "built-in"))
            .ConfigureServices(s => s.AddKeyedSingleton(nameof(OAuthService), new HttpClient(server))));

    private static async Task<string> Add(HttpClient client, string authority)
    {
        var added = await client.PostAsJsonAsync("/api/v1/connections", new
        {
            type = "oauth2",
            name = "Mine",
            values = new
            {
                url = "https://api.test",
                authority,
                clientId = "homelens",
                clientSecret = "test-only-secret",
                scopes = "things.read"
            }
        });
        return (await added.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();
    }

    [Test]
    public async Task Consent_is_asked_where_the_server_says_and_a_new_address_signs_out()
    {
        using var app = Start(new SignIn());
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var id = await Add(client, "https://auth.test");

        var begun = await client.PostAsync($"/api/v1/connections/{id}/oauth", null);
        var consent = new Uri((await begun.Content.ReadFromJsonAsync<JsonObject>())!["url"]!.GetValue<string>());
        var query = QueryHelpers.ParseQuery(consent.Query);
        await client.GetAsync($"/api/v1/oauth/callback?code=c&state={query["state"]}");
        var connected = await client.GetStringAsync("/api/v1/connections");
        await client.PutAsJsonAsync($"/api/v1/connections/{id}",
            new { values = new { authority = "https://other.test", clientSecret = "test-only-secret" } });
        var moved = await client.GetStringAsync("/api/v1/connections");

        Assert.Multiple(() =>
        {
            Assert.That(consent.GetLeftPart(UriPartial.Path), Is.EqualTo("https://auth.test/authorize"));
            Assert.That(query["scope"].ToString(), Is.EqualTo("things.read offline_access"));
            Assert.That(connected, Does.Contain("\"connected\":true"));
            Assert.That(moved, Does.Contain("\"connected\":false"));
        });
    }

    [TestCase("http://auth.test", "https")]
    [TestCase("https://impostor.test", "something other")]
    public async Task A_server_that_cannot_be_trusted_is_refused(string authority, string reason)
    {
        using var app = Start(new SignIn());
        var client = app.CreateClient();
        var id = await Add(client, authority);

        var response = await client.PostAsync($"/api/v1/connections/{id}/oauth", null);

        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain(reason));
    }

    private sealed class SignIn : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var address = request.RequestUri!;
            var issuer = address.Host == "impostor.test" ? "https://auth.test" : $"https://{address.Host}";
            var body = address.AbsolutePath == "/token"
                ? """{ "access_token": "a", "refresh_token": "r", "expires_in": 3600 }"""
                : $$"""{ "issuer": "{{issuer}}", "authorization_endpoint": "{{issuer}}/authorize", "token_endpoint": "{{issuer}}/token" }""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
