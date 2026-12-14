using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Calendar;

public sealed class CalendarSettings
{
    [Display(GroupName = "Calendars")]
    public List<CalendarSource> Calendars { get; set; } = [];

    [Display(GroupName = "Display")]
    public int DaysAhead { get; set; } = 10;

    [Display(GroupName = "Display", Name = "Most events shown")]
    public int MaxEvents { get; set; } = 10;

    [Display(GroupName = "Titles", Name = "Hidden titles", Description = "Events whose title contains one of these are left out.")]
    public List<string> ExcludeTitles { get; set; } = [];

    [Display(GroupName = "Titles", Name = "Title replacements")]
    public List<TitleReplacement> Replacements { get; set; } = [];
}

public sealed class CalendarSource
{
    public string? Name { get; set; }

    /// <summary>Encrypted: a private calendar address is its own password.</summary>
    [Secret]
    [Display(Name = "Address", Description = "An iCal (.ics) or webcal address.")]
    public string? Url { get; set; }

    [DataType("color")]
    public string? Color { get; set; }

    [AllowedValues("dot", "people", "person", "ball", "home", "calendar")]
    public string Symbol { get; set; } = "dot";
}

public sealed class TitleReplacement
{
    [Display(Name = "Replace")]
    public string? From { get; set; }

    [Display(Name = "With")]
    public string? To { get; set; }
}

public sealed class CalendarWidgetOptions
{
    [Display(Name = "Only these calendars", Description = "Calendar names. Leave empty for all.")]
    public List<string> Calendars { get; set; } = [];
}

/// <param name="Max">How many to show; more are sent so that a widget can pick calendars first.</param>
public sealed record CalendarData(IReadOnlyList<CalendarEntry> Events, int Max);

/// <param name="Start">A date for an all-day event, otherwise a time with its offset.</param>
/// <param name="End">As <paramref name="Start"/>; for an all-day event, its last day.</param>
public sealed record CalendarEntry(
    string Title, string Start, string End, bool AllDay, string? Calendar, string? Color, string Symbol);

/// <summary>Upcoming events from iCalendar (.ics) addresses.</summary>
public sealed class CalendarPlugin : IHomeLensPlugin
{
    public Type SettingsType => typeof(CalendarSettings);

    public Type WidgetOptionsType => typeof(CalendarWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(5);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<CalendarSettings>();
        var sources = settings.Calendars.Where(c => !string.IsNullOrWhiteSpace(c.Url)).ToList();
        if (sources.Count == 0)
            throw new PluginConfigurationException("add a calendar address");

        var files = await Task.WhenAll(sources.Select(async source =>
            (Source: source, Text: await context.Http.GetStringAsync(Address(source), cancellationToken))));

        return Upcoming(files, settings, context.Time.GetUtcNow());
    }

    public static Uri Address(CalendarSource source)
    {
        // Calendar apps hand out webcal:// links, which are https underneath.
        var url = source.Url?.Replace("webcal://", "https://", StringComparison.OrdinalIgnoreCase);
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri
            : throw new PluginConfigurationException("each calendar needs an http, https or webcal address");
    }

    public static CalendarData Upcoming(
        IEnumerable<(CalendarSource Source, string Text)> files, CalendarSettings settings, DateTimeOffset now)
    {
        var excluded = settings.ExcludeTitles.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        var from = new CalDateTime(now.UtcDateTime.AddDays(-1));
        var until = now.UtcDateTime.AddDays(settings.DaysAhead);

        var events = files.SelectMany(file => Ical.Net.Calendar.Load(file.Text)!
                .GetOccurrences<CalendarEvent>(from)
                .TakeWhile(o => o.Period.StartTime.AsUtc < until)
                .Select(o => (file.Source, Event: (CalendarEvent)o.Source, o.Period)))
            .Where(e => !excluded.Any(x => (e.Event.Summary ?? "").Contains(x, StringComparison.OrdinalIgnoreCase)) &&
                End(e.Period) > now.UtcDateTime)
            .GroupBy(e => e.Source)
            .SelectMany(source => source.OrderBy(e => e.Period.StartTime.AsUtc).Take(settings.MaxEvents))
            .OrderBy(e => e.Period.StartTime.AsUtc)
            .Select(e => new CalendarEntry(
                Rename(e.Event.Summary ?? "(no title)", settings.Replacements),
                Format(e.Period.StartTime), Last(e.Period), !e.Period.StartTime.HasTime,
                e.Source.Name, e.Source.Color, e.Source.Symbol));

        return new CalendarData([.. events], settings.MaxEvents);
    }

    private static string Rename(string title, List<TitleReplacement> replacements) =>
        replacements.Where(r => !string.IsNullOrEmpty(r.From)).Aggregate(title,
            (current, r) => current.Replace(r.From!, r.To ?? "", StringComparison.OrdinalIgnoreCase));

    // An all-day event's end is the day after its last.
    private static string Last(Period period)
    {
        var end = period.EffectiveEndTime ?? period.StartTime;
        if (period.StartTime.HasTime)
            return Format(end);

        var last = end.Value.Date.AddDays(-1);
        return (last < period.StartTime.Value.Date ? period.StartTime.Value : last)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static DateTime End(Period period) =>
        (period.EffectiveEndTime ?? period.StartTime).AsUtc;

    private static string Format(CalDateTime start) => start.HasTime
        ? new DateTimeOffset(start.AsUtc, TimeSpan.Zero).ToString("o", CultureInfo.InvariantCulture)
        : start.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
