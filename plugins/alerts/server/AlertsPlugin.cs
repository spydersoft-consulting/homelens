using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Alerts;

public sealed class AlertsSettings
{
    [Display(GroupName = "Sources", Name = "Alert sources")]
    public List<AlertSource> Sources { get; set; } = [];

    [Display(GroupName = "Alerts", Name = "Show pending alerts")]
    public bool ShowPending { get; set; } = true;

    [Display(GroupName = "Alerts", Name = "Hidden alerts", Description = "Alert names that are never shown.")]
    public List<string> ExcludeNames { get; set; } = ["Watchdog", "InfoInhibitor"];

    [Display(GroupName = "Alerts", Name = "Take over the screen", Description = "When a new critical alert starts firing.")]
    public bool Takeover { get; set; }

    [Display(GroupName = "Status pages", Name = "Status pages")]
    public List<StatusPage> StatusPages { get; set; } = [];

    [Display(GroupName = "Status pages", Name = "Ignored components", Description = "Status page components, by id or name.")]
    public List<string> IgnoreComponents { get; set; } = [];
}

public sealed class AlertSource
{
    public string? Name { get; set; }

    [Display(Name = "Address", Description = "The address before /api/v1/alerts. Grafana: …/api/prometheus/grafana.")]
    public string? Url { get; set; }

    [Display(Name = "Tenant", Description = "Mimir's X-Scope-OrgID, if it needs one.")]
    public string? Tenant { get; set; }

    [Secret]
    public string? Token { get; set; }
}

public sealed class StatusPage
{
    public string? Name { get; set; }

    [Display(Name = "Address", Description = "The page's own address, such as https://status.example.com.")]
    public string? Url { get; set; }
}

public sealed record AlertsData(
    IReadOnlyList<Alert> Alerts, IReadOnlyList<PageStatus> Statuses, IReadOnlyList<string> Problems);

/// <param name="State">firing or pending.</param>
public sealed record Alert(
    string Name, string Source, string State, string? Severity, string? Summary, string? Description,
    DateTimeOffset? Since);

/// <param name="Indicator">none, minor, major, critical or maintenance.</param>
public sealed record PageStatus(string Name, string Indicator, IReadOnlyList<string> Details);

/// <summary>Active alerts from Prometheus-compatible servers, and the state of Statuspage pages.</summary>
public sealed class AlertsPlugin : IHomeLensPlugin
{
    // What was already firing when the plugin started is not news.
    private HashSet<string>? _firing;

    public Type SettingsType => typeof(AlertsSettings);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(1);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<AlertsSettings>();
        if (settings.Sources.Count == 0 && settings.StatusPages.Count == 0)
            throw new PluginConfigurationException("add an alert source or a status page");

        var problems = new List<string>();

        async Task<T?> Try<T>(string? name, Func<Task<T>> read) where T : class
        {
            try
            {
                return await read();
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException
                                       && !cancellationToken.IsCancellationRequested)
            {
                lock (problems)
                    problems.Add($"{name ?? "A source"}: {Reason(ex)}");
                return null;
            }
        }

        var alerts = Task.WhenAll(settings.Sources.Select(source => Try(source.Name, async () =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Address(source.Url, "api/v1/alerts"));
            if (!string.IsNullOrWhiteSpace(source.Tenant))
                request.Headers.Add("X-Scope-OrgID", source.Tenant);
            if (!string.IsNullOrWhiteSpace(source.Token))
                request.Headers.Authorization = Authorization(source.Token);

            using var response = await context.Http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<AlertsResponse>(cancellationToken);
            return Read(source.Name ?? "", body?.Data?.Alerts ?? [], settings).ToList();
        })));

        var statuses = Task.WhenAll(settings.StatusPages.Select(page => Try(page.Name, async () =>
        {
            var summary = await context.Http.GetFromJsonAsync<StatusSummary>(
                Address(page.Url, "api/v2/summary.json"), cancellationToken);
            return Status(page.Name ?? summary?.Page?.Name ?? "", summary!, settings.IgnoreComponents);
        })));

        var found = Order((await alerts).Where(a => a is not null).SelectMany(a => a!));
        if (settings.Takeover)
            Announce(context, found);

        return new AlertsData(
            found,
            [.. (await statuses).Where(s => s is not null).Select(s => s!)],
            problems);
    }

    /// <summary>Shown on screens, so without the exception's text, which can hold addresses.</summary>
    public static string Reason(Exception exception) => exception switch
    {
        HttpRequestException { StatusCode: { } status } =>
            $"{(int)status} {Regex.Replace(status.ToString(), "(?<=[a-z])(?=[A-Z])", " ")}",
        HttpRequestException => "could not connect",
        OperationCanceledException => "timed out",
        _ => "unexpected reply, check the address"
    };

    private void Announce(PluginContext context, IReadOnlyList<Alert> alerts)
    {
        var critical = alerts
            .Where(a => a.State == "firing" && string.Equals(a.Severity, "critical", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(a => $"{a.Source}/{a.Name}/{a.Since:O}");
        if (_firing is not null)
        {
            foreach (var (key, alert) in critical.Where(a => !_firing.Contains(a.Key)))
            {
                context.Notify?.Invoke(new ScreenNotice(
                    key, alert.Summary ?? alert.Name, alert.Description, true, TimeSpan.FromMinutes(2)));
            }
        }

        _firing = [.. critical.Keys];
    }

    public static Uri Address(string? url, string path) =>
        Uri.TryCreate(url?.TrimEnd('/') + "/" + path, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri
            : throw new PluginConfigurationException("each source needs an http or https address");

    private static AuthenticationHeaderValue Authorization(string token)
    {
        var parts = token.Trim().Split(' ', 2);
        return parts.Length == 2
            ? new AuthenticationHeaderValue(parts[0], parts[1])
            : new AuthenticationHeaderValue("Bearer", parts[0]);
    }

    public static IEnumerable<Alert> Read(string source, IEnumerable<RawAlert> alerts, AlertsSettings settings)
    {
        var excluded = settings.ExcludeNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var alert in alerts)
        {
            // Prometheus says firing and pending; Grafana says Alerting, Pending and variants such as "Normal (NoData)".
            var state = alert.State?.Split(' ')[0].ToLowerInvariant() switch
            {
                "firing" or "alerting" => "firing",
                "pending" when settings.ShowPending => "pending",
                _ => null
            };
            var name = alert.Labels?.GetValueOrDefault("alertname") ?? "Alert";
            if (state is null || excluded.Contains(name))
                continue;

            yield return new Alert(name, source, state, alert.Labels?.GetValueOrDefault("severity"),
                alert.Annotations?.GetValueOrDefault("summary"),
                alert.Annotations?.GetValueOrDefault("description"), alert.ActiveAt);
        }
    }

    public static IReadOnlyList<Alert> Order(IEnumerable<Alert> alerts) =>
    [
        .. alerts.OrderBy(a => a.State == "firing" ? 0 : 1)
            .ThenBy(a => a.Severity?.ToLowerInvariant() switch { "critical" => 0, "warning" => 1, _ => 2 })
            .ThenByDescending(a => a.Since)
    ];

    public static PageStatus Status(string name, StatusSummary summary, IReadOnlyList<string> ignore)
    {
        var ignored = ignore.ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Ignored(StatusComponent c) => ignored.Contains(c.Id ?? "") || ignored.Contains(c.Name ?? "");

        var components = (summary.Components ?? [])
            .Where(c => c.Status != "operational" && !Ignored(c))
            .ToList();
        var incidents = (summary.Incidents ?? [])
            .Where(i => i.Components is not { Count: > 0 } || !i.Components.All(Ignored))
            .ToList();

        // With nothing left once the ignored parts are gone, the page's overall indicator does not count either.
        var indicator = components.Count == 0 && incidents.Count == 0 ? "none" : summary.Status?.Indicator ?? "none";
        if (indicator == "none" && (components.Count > 0 || incidents.Count > 0))
            indicator = "minor";

        return new PageStatus(name, indicator,
        [
            .. incidents.Select(i => i.Name ?? "Incident"),
            .. components.Select(c => $"{c.Name}: {c.Status?.Replace('_', ' ')}")
        ]);
    }
}

public sealed record AlertsResponse(AlertList? Data);

public sealed record AlertList(List<RawAlert>? Alerts);

public sealed record RawAlert(
    Dictionary<string, string>? Labels, Dictionary<string, string>? Annotations, string? State,
    DateTimeOffset? ActiveAt);

public sealed record StatusSummary(
    StatusPageName? Page, StatusIndicator? Status, List<StatusComponent>? Components,
    List<StatusIncident>? Incidents);

public sealed record StatusPageName(string? Name);

public sealed record StatusIndicator(string? Indicator);

public sealed record StatusComponent(string? Id, string? Name, string? Status);

public sealed record StatusIncident(string? Name, List<StatusComponent>? Components);
