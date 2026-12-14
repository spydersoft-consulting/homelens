using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Tasks;

public sealed class TasksSettings
{
    [Display(GroupName = "Google account", Name = "Client ID", Description = "Of an OAuth client of type web application, with the Tasks API enabled.")]
    public string? ClientId { get; set; }

    [Secret]
    [Display(GroupName = "Google account", Name = "Client secret")]
    public string? ClientSecret { get; set; }

    [Display(GroupName = "Tasks", Description = "List names. Leave empty for every list.")]
    public List<string> Lists { get; set; } = [];

    [Display(GroupName = "Tasks", Name = "Days ahead", Description = "Tasks due later than this are left out.")]
    public int DaysAhead { get; set; } = 21;

    [Display(GroupName = "Tasks", Name = "Show tasks without a date")]
    public bool Undated { get; set; } = true;

    [Display(GroupName = "Tasks", Name = "Most tasks shown")]
    public int MaxTasks { get; set; } = 15;
}

public sealed class TasksWidgetOptions
{
    [Display(Name = "Only these lists", Description = "List names. Leave empty for all.")]
    public List<string> Lists { get; set; } = [];
}

/// <param name="Max">How many to show; more are sent so that a widget can pick lists first.</param>
public sealed record TasksData(IReadOnlyList<TaskEntry> Tasks, int Max);

/// <param name="Due">A date; Google keeps no time for a task.</param>
public sealed record TaskEntry(string Id, string ListId, string List, string Title, string? Due);

/// <summary>Open tasks from Google Tasks, which an interactive view can check off.</summary>
public sealed class TasksPlugin : IHomeLensPlugin, IPluginOAuth, IPluginActions
{
    private const string Api = "https://tasks.googleapis.com/tasks/v1/";

    public Type SettingsType => typeof(TasksSettings);

    public Type WidgetOptionsType => typeof(TasksWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(5);

    public OAuthRequest? Authorization(PluginContext context)
    {
        var settings = context.SettingsAs<TasksSettings>();
        return string.IsNullOrWhiteSpace(settings.ClientId) || string.IsNullOrWhiteSpace(settings.ClientSecret)
            ? null
            : new OAuthRequest(
                new Uri("https://accounts.google.com/o/oauth2/v2/auth"),
                new Uri("https://oauth2.googleapis.com/token"),
                settings.ClientId.Trim(), settings.ClientSecret.Trim(),
                ["https://www.googleapis.com/auth/tasks"],
                // Without these Google gives no refresh token, or none the second time.
                new Dictionary<string, string> { ["access_type"] = "offline", ["prompt"] = "consent" });
    }

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<TasksSettings>();
        var lists = (await SendAsync<Listing<TaskList>>(
            context, HttpMethod.Get, "users/@me/lists?maxResults=100", null, cancellationToken)).Items ?? [];

        var wanted = settings.Lists.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = new List<TaskEntry>();
        foreach (var list in lists.Where(l => wanted.Count == 0 || wanted.Contains(l.Title ?? "")))
        {
            var tasks = await SendAsync<Listing<GoogleTask>>(context, HttpMethod.Get,
                $"lists/{Uri.EscapeDataString(list.Id)}/tasks?showCompleted=false&maxResults=100", null, cancellationToken);
            entries.AddRange((tasks.Items ?? [])
                .Where(t => !string.IsNullOrWhiteSpace(t.Title))
                .Select(t => new TaskEntry(t.Id, list.Id, list.Title ?? "", t.Title!, t.Due?[..10])));
        }

        return new TasksData(
            Due(entries, settings, DateOnly.FromDateTime(context.Time.GetLocalNow().DateTime)), settings.MaxTasks);
    }

    /// <summary>The soonest due first, then those without a date.</summary>
    public static IReadOnlyList<TaskEntry> Due(IEnumerable<TaskEntry> entries, TasksSettings settings, DateOnly today)
    {
        var last = today.AddDays(settings.DaysAhead).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return
        [
            .. entries
                .Where(e => e.Due is null ? settings.Undated : string.CompareOrdinal(e.Due, last) <= 0)
                .OrderBy(e => e.Due is null)
                .ThenBy(e => e.Due, StringComparer.Ordinal)
                .GroupBy(e => e.ListId)
                .SelectMany(list => list.Take(settings.MaxTasks))
                .OrderBy(e => e.Due is null)
                .ThenBy(e => e.Due, StringComparer.Ordinal)
        ];
    }

    public async Task ActAsync(PluginContext context, string action, JsonElement arguments, CancellationToken cancellationToken)
    {
        var status = action switch
        {
            "complete" => "completed",
            "reopen" => "needsAction",
            _ => throw new PluginConfigurationException("unknown action")
        };
        if (Text(arguments, "list") is not { } list || Text(arguments, "task") is not { } task)
            throw new PluginConfigurationException("name the list and the task");

        await SendAsync<GoogleTask>(context, HttpMethod.Patch,
            $"lists/{Uri.EscapeDataString(list)}/tasks/{Uri.EscapeDataString(task)}", new { status }, cancellationToken);
    }

    private static string? Text(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text && text is not ("." or "..")
            ? text
            : null;

    private static async Task<T> SendAsync<T>(PluginContext context, HttpMethod method, string path, object? body,
        CancellationToken cancellationToken)
    {
        if (context.AccessToken is null)
            throw new PluginConfigurationException("connect a Google account on the administration page");

        using var request = new HttpRequestMessage(method, Api + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        using var response = await context.Http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(cancellationToken))!;
    }

    private sealed record Listing<T>(List<T>? Items);

    private sealed record TaskList(string Id, string? Title);

    private sealed record GoogleTask(string Id, string? Title, string? Due);
}
