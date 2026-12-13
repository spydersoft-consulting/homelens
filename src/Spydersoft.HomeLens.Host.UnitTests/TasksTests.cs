using System.Net;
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
            using var scope = factory.Services.CreateScope();
            var oauth = scope.ServiceProvider.GetRequiredService<OAuthService>();
            var request = new OAuthRequest(new Uri("https://example.test/auth"), new Uri("https://example.test/token"),
                "id", "test-only", ["scope"]);

            var url = new Uri(oauth.Begin("tasks", request, "https://home.test/callback"));
            var state = System.Web.HttpUtility.ParseQueryString(url.Query)["state"]!;
            var first = await oauth.CompleteAsync(state, "code", CancellationToken.None);
            var again = await oauth.CompleteAsync(state, "code", CancellationToken.None);
            var access = await oauth.AccessTokenAsync("tasks", request, CancellationToken.None);
            var shown = await factory.CreateClient().GetStringAsync("/api/v1/plugins/tasks/settings");

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo("tasks"));
                Assert.That(again, Is.Null);
                Assert.That(access, Is.EqualTo("access"));
                Assert.That(shown, Does.Not.Contain("refresh"));
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(data, recursive: true);
        }
    }
}
