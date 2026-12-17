using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Charts;

public sealed class ChartsSettings
{
    public List<Chart> Charts { get; set; } = [];
}

public sealed class Chart
{
    [Display(Description = "Its title, and what a widget asks for.")]
    public string? Name { get; set; }

    [Connection(PluginConnection.Grafana, PluginConnection.WebApi)]
    [Display(Description = "Grafana, or a web API whose address is the one before /api/v1/query_range.")]
    public string? Connection { get; set; }

    [Display(Name = "Data source", Description = "For Grafana: its name or uid. Empty uses the default one.")]
    public string? DataSource { get; set; }

    [Display(Description = "PromQL, as in the panel's query.")]
    public string? Query { get; set; }

    [Display(Description = "states is a timeline where 0 is down, unless thresholds say otherwise.")]
    [AllowedValues("line", "stat", "gauge", "states")]
    public string Style { get; set; } = "line";

    [AllowedValues("1h", "6h", "24h", "7d")]
    public string Range { get; set; } = "6h";

    [Display(Description = "percent is 0 to 100, fraction is 0 to 1.")]
    [AllowedValues("number", "percent", "fraction", "bytes", "bytes per second", "seconds", "celsius")]
    public string Unit { get; set; } = "number";

    [Display(Description = "How each series is named, such as {{instance}}.")]
    public string? Legend { get; set; }

    [Display(Name = "Warn at")]
    public double? Warn { get; set; }

    [Display(Name = "Critical at", Description = "Set it below the warning when low values are the bad ones.")]
    public double? Critical { get; set; }

    [Display(Name = "Gauge maximum")]
    public double? Max { get; set; }
}

public sealed class ChartsWidgetOptions
{
    [Display(Name = "Chart", Description = "The name of a chart from the plugin's settings. Empty shows the first.")]
    public string? Chart { get; set; }
}

public sealed record ChartsData(IReadOnlyList<ChartData> Charts);

/// <param name="From">Unix seconds, as are the times of the points.</param>
/// <param name="Step">Seconds between points; a longer gap means there was nothing.</param>
/// <param name="Hidden">Series left out because there were too many to read.</param>
public sealed record ChartData(
    string Name, string Style, string Unit, double? Warn, double? Critical, double? Max,
    long From, long To, long Step, IReadOnlyList<Series> Series, int Hidden = 0, string? Problem = null);

/// <param name="Points">Each is a time and a value, or null where the value is not a number.</param>
public sealed record Series(string Name, IReadOnlyList<double?[]> Points);

public sealed record GrafanaSettings(Dictionary<string, DataSource>? Datasources, string? DefaultDatasource);

public sealed record DataSource(string? Uid, string? Type, string? Name);

public sealed record RangeResponse(RangeData? Data);

public sealed record RangeData(List<RawSeries>? Result);

public sealed record RawSeries(Dictionary<string, string>? Metric, List<JsonElement[]>? Values);

/// <summary>Charts of PromQL queries, asked of anything that answers as Prometheus does.</summary>
public sealed partial class ChartsPlugin : IHomeLensPlugin
{
    private const int Points = 200;

    public Type SettingsType => typeof(ChartsSettings);

    public Type WidgetOptionsType => typeof(ChartsWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(1);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var charts = context.SettingsAs<ChartsSettings>().Charts;
        if (charts.Count == 0)
            throw new PluginConfigurationException("add a chart");

        // Several charts can name one Grafana, which is asked for its data sources once.
        var grafanas = new ConcurrentDictionary<string, Lazy<Task<GrafanaSettings>>>();
        return new ChartsData(await Task.WhenAll(
            charts.Select(chart => ReadAsync(context, chart, grafanas, cancellationToken))));
    }

    private static async Task<ChartData> ReadAsync(
        PluginContext context, Chart chart, ConcurrentDictionary<string, Lazy<Task<GrafanaSettings>>> grafanas,
        CancellationToken cancellationToken)
    {
        var to = context.Time.GetUtcNow().ToUnixTimeSeconds();
        var span = chart.Range switch { "1h" => 3600, "24h" => 86_400, "7d" => 604_800, _ => 21_600 };
        var step = Math.Max(15, span / Points);
        var empty = new ChartData(chart.Name ?? "Chart", chart.Style, chart.Unit, chart.Warn, chart.Critical,
            chart.Max, to - span, to, step, []);

        if (string.IsNullOrWhiteSpace(chart.Query))
            return empty with { Problem = "write a query" };
        if (context.Connection(chart.Connection) is not { } connection)
            return empty with { Problem = "choose a connection" };

        try
        {
            var path = "";
            if (connection.Type == PluginConnection.Grafana)
            {
                var grafana = await grafanas.GetOrAdd(connection.Id,
                    _ => new(() => SettingsAsync(context, connection, cancellationToken))).Value;
                path = $"api/datasources/proxy/uid/{Uri.EscapeDataString(Uid(grafana, chart.DataSource))}/";
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, connection.Address(
                path + $"api/v1/query_range?query={Uri.EscapeDataString(chart.Query)}&start={to - span}&end={to}&step={step}"));
            connection.Authorize(request);

            using var response = await context.Http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<RangeResponse>(cancellationToken);
            var found = body?.Data?.Result ?? [];
            var most = chart.Style switch { "line" => 5, "stat" => 4, "gauge" => 8, _ => 12 };
            return empty with
            {
                Series = [.. Read(found, chart).Take(most)],
                Hidden = Math.Max(0, found.Count - most)
            };
        }
        // Screens show this, so it holds nothing of the exception's text.
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException
                                       or PluginConfigurationException && !cancellationToken.IsCancellationRequested)
        {
            return empty with { Problem = Reason(ex) };
        }
    }

    private static async Task<GrafanaSettings> SettingsAsync(
        PluginContext context, PluginConnection connection, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, connection.Address("api/frontend/settings"));
        connection.Authorize(request);

        using var response = await context.Http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<GrafanaSettings>(cancellationToken) ?? new(null, null);
    }

    /// <summary>The uid of the data source a chart names, or of the one to use when it names none.</summary>
    public static string Uid(GrafanaSettings grafana, string? wanted)
    {
        var all = grafana.Datasources?.Values.Where(d => d.Uid is not null).ToList() ?? [];
        bool Is(DataSource source, string? name) => string.Equals(source.Name, name, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(wanted))
        {
            var named = wanted.Trim();
            return (all.FirstOrDefault(d => d.Uid == named) ?? all.FirstOrDefault(d => Is(d, named)))?.Uid
                   ?? throw new PluginConfigurationException("Grafana has no data source of that name");
        }

        var prometheus = all.Where(d => d.Type == "prometheus").ToList();
        return (prometheus.FirstOrDefault(d => Is(d, grafana.DefaultDatasource)) ??
                (prometheus.Count == 1 ? prometheus[0] : null))?.Uid
               ?? throw new PluginConfigurationException("name a data source");
    }

    public static string Reason(Exception exception) => exception switch
    {
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.BadRequest } => "the query was refused",
        HttpRequestException { StatusCode: { } status } => $"{(int)status} from the server",
        HttpRequestException => "could not connect",
        OperationCanceledException => "timed out",
        PluginConfigurationException => exception.Message,
        _ => "unexpected reply, check the address"
    };

    public static IEnumerable<Series> Read(IEnumerable<RawSeries> found, Chart chart) =>
        found.Select(series => new Series(
                Name(series.Metric ?? [], chart),
                [
                    .. (series.Values ?? []).Select(pair => new double?[]
                    {
                        pair[0].GetDouble(),
                        double.TryParse(pair[1].GetString(), CultureInfo.InvariantCulture, out var value) &&
                        double.IsFinite(value)
                            ? value
                            : null
                    })
                ]))
            .OrderBy(series => series.Name, StringComparer.OrdinalIgnoreCase);

    private static string Name(Dictionary<string, string> labels, Chart chart)
    {
        if (!string.IsNullOrWhiteSpace(chart.Legend))
            return Label().Replace(chart.Legend, m => labels.GetValueOrDefault(m.Groups[1].Value) ?? "");

        var named = string.Join(", ", labels.Where(l => l.Key != "__name__").Select(l => l.Value));
        return named.Length > 0 ? named : labels.GetValueOrDefault("__name__") ?? "";
    }

    [GeneratedRegex(@"\{\{\s*(\w+)\s*\}\}")]
    private static partial Regex Label();
}
