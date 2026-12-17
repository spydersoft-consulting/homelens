using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Spydersoft.HomeLens.Plugin.Charts;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class ChartsPluginTests
{
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static async Task<ChartData> FetchAsync(
        Answer answer, Chart chart, string type = PluginConnection.WebApi)
    {
        using var http = new HttpClient(answer);
        var context = new PluginContext(NullLogger.Instance, TimeProvider.System, http,
            new ChartsSettings { Charts = [chart] })
        {
            Connections = new Dictionary<string, PluginConnection>
            {
                ["c"] = new("c", type, "Metrics",
                    new Dictionary<string, string> { ["url"] = "http://metrics.example/prometheus" })
            }
        };
        return ((ChartsData)(await new ChartsPlugin().FetchAsync(context, default))!).Charts.Single();
    }

    [Test]
    public async Task Reads_a_range_and_names_each_series()
    {
        using var answer = new Answer(HttpStatusCode.OK, """
            { "data": { "result": [
              { "metric": { "__name__": "up", "instance": "nas" }, "values": [[100, "1"], [200, "NaN"]] }
            ] } }
            """);

        var chart = await FetchAsync(answer,
            new Chart { Connection = "c", Query = "up{job=\"a\"}", Legend = "host {{instance}}" });

        Assert.Multiple(() =>
        {
            Assert.That(answer.Asked!.AbsolutePath, Is.EqualTo("/prometheus/api/v1/query_range"));
            Assert.That(answer.Asked.Query, Does.Contain("query=up%7Bjob%3D%22a%22%7D"));
            Assert.That(chart.Series.Single().Name, Is.EqualTo("host nas"));
            Assert.That(chart.Series.Single().Points.Select(p => p[1]), Is.EqualTo(new double?[] { 1, null }));
        });
    }

    [Test]
    public async Task A_refused_query_is_said_without_the_servers_words()
    {
        using var answer = new Answer(HttpStatusCode.BadRequest, """{ "error": "secret detail" }""");

        var chart = await FetchAsync(answer, new Chart { Connection = "c", Query = "up(" });

        Assert.That(chart.Problem, Is.EqualTo("the query was refused"));
    }

    [TestCase(null, "mimir")]
    [TestCase("Loki", "logs")]
    [TestCase("mimir", "mimir")]
    public void Finds_the_data_source_a_chart_names(string? named, string uid)
    {
        var grafana = new GrafanaSettings(new()
        {
            ["Mimir"] = new("mimir", "prometheus", "Mimir"),
            ["Loki"] = new("logs", "loki", "Loki")
        }, "Loki");

        Assert.That(ChartsPlugin.Uid(grafana, named), Is.EqualTo(uid));
    }

    [Test]
    public async Task Asks_Grafana_for_the_data_source_and_queries_through_it()
    {
        using var answer = new Answer(HttpStatusCode.OK, """
            { "datasources": { "Mimir": { "uid": "abc", "type": "prometheus", "name": "Mimir" } },
              "data": { "result": [] } }
            """);

        var chart = await FetchAsync(answer, new Chart { Connection = "c", Query = "up" }, PluginConnection.Grafana);

        Assert.Multiple(() =>
        {
            Assert.That(chart.Problem, Is.Null);
            Assert.That(answer.Asked!.AbsolutePath,
                Is.EqualTo("/prometheus/api/datasources/proxy/uid/abc/api/v1/query_range"));
        });
    }

    [Test]
    public async Task A_chart_without_a_connection_says_so()
    {
        using var answer = new Answer(HttpStatusCode.OK, "{}");

        var chart = await FetchAsync(answer, new Chart { Query = "up" });

        Assert.That(chart.Problem, Is.EqualTo("choose a connection"));
    }
}
