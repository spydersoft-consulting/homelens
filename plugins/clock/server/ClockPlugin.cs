using System.ComponentModel.DataAnnotations;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Clock;

public sealed class ClockSettings
{
    [Display(Name = "24-hour clock")]
    public bool Hour24 { get; set; } = true;
}

public sealed class ClockWidgetOptions
{
    [Display(Name = "Clock format")]
    [AllowedValues("12-hour", "24-hour")]
    public string? Format { get; set; }
}

public sealed record ClockData(bool Hour24);

public sealed class ClockPlugin : IHomeLensPlugin
{
    public Type SettingsType => typeof(ClockSettings);

    public Type WidgetOptionsType => typeof(ClockWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromHours(1);

    public Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new ClockData(context.SettingsAs<ClockSettings>().Hour24));
}
