using System.Globalization;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Calendar;

public sealed class CalendarSettings
{
    /// <summary>Encrypted as a whole: a private calendar address is its own password.</summary>
    [Secret]
    public List<CalendarSource> Calendars { get; set; } = [];

    public int DaysAhead { get; set; } = 14;
    public int MaxEvents { get; set; } = 10;

    /// <summary>Events whose title is one of these are left out.</summary>
    public List<string> ExcludeTitles { get; set; } = [];
}

public sealed class CalendarSource
{
    public string? Name { get; set; }
    public string? Url { get; set; }
}

public sealed record CalendarData(IReadOnlyList<CalendarEntry> Events);

/// <param name="Start">A date for an all-day event, otherwise a time with its offset.</param>
public sealed record CalendarEntry(string Title, string Start, bool AllDay, string? Calendar);

/// <summary>Upcoming events from iCalendar (.ics) addresses.</summary>
public sealed class CalendarPlugin : IHomeLensPlugin
{
    public Type SettingsType => typeof(CalendarSettings);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(5);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<CalendarSettings>();
        if (settings.Calendars.Count == 0)
            throw new PluginConfigurationException("add a calendar address");

        var files = await Task.WhenAll(settings.Calendars.Select(async source =>
            (source.Name, Text: await context.Http.GetStringAsync(Address(source), cancellationToken))));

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
        IEnumerable<(string? Name, string Text)> files, CalendarSettings settings, DateTimeOffset now)
    {
        var excluded = settings.ExcludeTitles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var from = new CalDateTime(now.UtcDateTime.AddDays(-1));
        var until = now.UtcDateTime.AddDays(settings.DaysAhead);

        var events = files.SelectMany(file => Ical.Net.Calendar.Load(file.Text)!
                .GetOccurrences<CalendarEvent>(from)
                .TakeWhile(o => o.Period.StartTime.AsUtc < until)
                .Select(o => (file.Name, Event: (CalendarEvent)o.Source, o.Period)))
            .Where(e => !excluded.Contains(e.Event.Summary ?? "") && End(e.Period) > now.UtcDateTime)
            .OrderBy(e => e.Period.StartTime.AsUtc)
            .Take(settings.MaxEvents)
            .Select(e => new CalendarEntry(
                e.Event.Summary ?? "(no title)", Format(e.Period.StartTime), !e.Period.StartTime.HasTime, e.Name));

        return new CalendarData([.. events]);
    }

    private static DateTime End(Period period) =>
        (period.EffectiveEndTime ?? period.StartTime).AsUtc;

    private static string Format(CalDateTime start) => start.HasTime
        ? new DateTimeOffset(start.AsUtc, TimeSpan.Zero).ToString("o", CultureInfo.InvariantCulture)
        : start.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
