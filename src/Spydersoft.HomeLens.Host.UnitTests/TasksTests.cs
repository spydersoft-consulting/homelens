using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Plugin.Tasks;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class TasksTests
{
    private sealed class TokenServer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"access_token":"access","refresh_token":"refresh","expires_in":3600}""",
                    Encoding.UTF8, "application/json")
            });
    }

    [Test]
    public void Puts_the_soonest_first_and_leaves_out_the_far_off()
    {
        TaskEntry Task(string title, string? due) => new(title, "l", "Home", title, due);

        var tasks = TasksPlugin.Due(
            [Task("undated", null), Task("far", "2026-03-01"), Task("soon", "2026-01-03"), Task("late", "2025-12-30")],
            new TasksSettings(), new DateOnly(2026, 1, 1));

        Assert.That(tasks.Select(t => t.Title), Is.EqualTo(new[] { "late", "soon", "undated" }));
    }

    [Test]
    public async Task Consent_is_used_once_and_the_refresh_token_stays_hidden()
    {
        var data = Directory.CreateTempSubdirectory("homelens-oauth-").FullName;
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
                .UseSetting("Data:Directory", data)
                .UseSetting("Admin:AllowAnonymous", "true")
                .ConfigureServices(s => s.AddKeyedSingleton(nameof(OAuthService), new HttpClient(new TokenServer()))));
            var client = factory.CreateClient(new() { AllowAutoRedirect = false });

            var added = await client.PostAsJsonAsync("/api/v1/connections",
                new { type = "google", name = "Home", values = new { clientId = "id", clientSecret = "test-only" } });
            var id = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
            var begun = await client.PostAsync($"/api/v1/connections/{id}/oauth", null);
            var url = new Uri((await begun.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!);
            var query = System.Web.HttpUtility.ParseQueryString(url.Query);
            var callback = $"/api/v1/oauth/callback?code=code&state={query["state"]}";
            var first = await client.GetAsync(callback);
            var again = await client.GetAsync(callback);
            var account = (await factory.Services.GetRequiredService<ConnectionService>()
                .ForAsync(new TasksSettings { Connection = id }, CancellationToken.None))[id!];
            var shown = await client.GetStringAsync("/api/v1/connections");

            Assert.Multiple(() =>
            {
                Assert.That(query["scope"], Is.EqualTo("https://www.googleapis.com/auth/tasks"));
                Assert.That(first.Headers.Location!.ToString(), Is.EqualTo("/admin/connections"));
                Assert.That(again.Headers.Location!.ToString(), Does.EndWith("failed"));
                Assert.That(account.AccessToken, Is.EqualTo("access"));
                Assert.That(shown, Does.Contain("\"connected\":true"));
                Assert.That(shown, Does.Not.Contain("test-only").And.Not.Contain("refresh"));
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(data, recursive: true);
        }
    }
}
