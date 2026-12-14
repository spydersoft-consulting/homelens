using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Sample.Countdown;

public sealed class CountdownSettings
{
    public List<CountdownDate> Dates { get; set; } = [];
}

public sealed class CountdownDate
{
    public string? Name { get; set; }

    [Display(Description = "As year-month-day, such as 2027-03-14.")]
    public string? Date { get; set; }
}

/// <summary>Days until each date that is still to come.</summary>
public sealed class CountdownPlugin : IHomeLensPlugin
{
    public Type SettingsType => typeof(CountdownSettings);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(15);

    public Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<CountdownSettings>();
        if (settings.Dates.Count == 0)
            throw new PluginConfigurationException("add a date");

        var today = DateOnly.FromDateTime(context.Time.GetLocalNow().Date);
        var rows = settings.Dates
            .Select(d => (d.Name, Date: DateOnly.TryParse(d.Date, CultureInfo.InvariantCulture, out var date) ? date : default))
            .Where(d => !string.IsNullOrWhiteSpace(d.Name) && d.Date >= today)
            .OrderBy(d => d.Date)
            .Select(d => new ListRow(d.Name!, Value: (d.Date.DayNumber - today.DayNumber) switch
            {
                0 => "today",
                1 => "tomorrow",
                var days => $"{days} days"
            }))
            .ToList();

        return Task.FromResult<object?>(new ListData(rows, "Coming up", "no dates ahead"));
    }
}
