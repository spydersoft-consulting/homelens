using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Home;

public sealed class HomeSettings
{
    [Display(Name = "Entities")]
    public List<HomeEntity> Entities { get; set; } = [];
}

public sealed class HomeEntity
{
    [HomeAssistantEntity]
    public string? Entity { get; set; }

    [Display(Description = "Leave empty to use the name from Home Assistant.")]
    public string? Name { get; set; }
}

public sealed class HomeWidgetOptions
{
    [Display(Name = "Entities", Description = "Leave empty to show the ones in the plugin's settings.")]
    public List<HomeEntity> Entities { get; set; } = [];

    [Display(Name = "Only these groups", Description = "Climate, Security, Energy, Presence, Media or Other.")]
    public List<string> Groups { get; set; } = [];
}

public sealed record HomeData(IReadOnlyList<HomeItem> Items);

/// <param name="Active">On, open, unlocked, home or playing.</param>
/// <param name="Shared">In the plugin's settings, so shown by widgets that choose no entities of their own.</param>
public sealed record HomeItem(
    string Id, string Name, string Group, string Value, bool Active, bool CanToggle, bool Shared = true);

/// <summary>Chosen entities from Home Assistant: climate, security, energy, presence and media.</summary>
public sealed class HomePlugin : IHomeLensPlugin, IPluginActions
{
    // Nothing that opens or unlocks a house is switched from a screen.
    private static readonly string[] Switchable = ["light", "switch", "fan", "input_boolean", "media_player"];

    public Type SettingsType => typeof(HomeSettings);

    public Type WidgetOptionsType => typeof(HomeWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromSeconds(15);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var chosen = Chosen(context);
        if (chosen.Count == 0)
            throw new PluginConfigurationException("add an entity");

        var states = (await Connection(context).StatesAsync(cancellationToken)).ToDictionary(s => s.EntityId);
        var shared = Named(context.SettingsAs<HomeSettings>().Entities).Select(e => e.Entity!.Trim()).ToHashSet();
        return new HomeData(
        [
            .. chosen.Select(entity =>
            {
                var id = entity.Entity!.Trim();
                var item = states.TryGetValue(id, out var state)
                    ? ToItem(state, entity.Name)
                    : new HomeItem(id, entity.Name ?? id, "Other", "Not found", false, false);
                return item with { Shared = shared.Contains(id) };
            })
        ]);
    }

    public async Task ActAsync(PluginContext context, string action, JsonElement arguments, CancellationToken cancellationToken)
    {
        var id = arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty("entity", out var value)
            ? value.GetString()
            : null;
        var domain = id?.Split('.')[0];
        if (action != "toggle" || domain is null || !Switchable.Contains(domain) ||
            !Chosen(context).Any(e => e.Entity!.Trim() == id))
            throw new PluginConfigurationException("that cannot be switched from here");

        await Connection(context).CallAsync(
            domain, domain == "media_player" ? "media_play_pause" : "toggle", id!, cancellationToken);
    }

    public static HomeItem ToItem(HomeAssistantState state, string? name)
    {
        var kind = state.Text("device_class");
        var unit = state.Text("unit_of_measurement");
        var (group, value, active) = state.Domain switch
        {
            "climate" => ("Climate", Climate(state), state.State != "off"),
            "weather" => ("Climate", $"{Degrees(state.Number("temperature"))} {Words(state.State)}".Trim(), false),
            "sensor" when kind is "temperature" or "humidity" => ("Climate", Measure(state.State, unit), false),
            "sensor" when kind is "power" or "energy" or "gas" or "water" => ("Energy", Measure(state.State, unit), false),
            "lock" => ("Security", Words(state.State), state.State != "locked"),
            "alarm_control_panel" => ("Security", Words(state.State), state.State == "triggered"),
            "cover" => ("Security", Words(state.State), state.State != "closed"),
            "binary_sensor" when kind is "door" or "window" or "garage_door" or "opening" =>
                ("Security", state.State == "on" ? "Open" : "Closed", state.State == "on"),
            "binary_sensor" when kind is "motion" or "occupancy" =>
                ("Security", state.State == "on" ? "Detected" : "Clear", state.State == "on"),
            "person" or "device_tracker" =>
                ("Presence", state.State == "not_home" ? "Away" : Words(state.State), state.State == "home"),
            "media_player" => ("Media",
                state.State == "playing" ? state.Text("media_title") ?? "Playing" : Words(state.State),
                state.State == "playing"),
            _ => ("Other", Measure(state.State, unit), state.State == "on")
        };

        return new HomeItem(state.EntityId,
            string.IsNullOrWhiteSpace(name) ? state.Text("friendly_name") ?? state.EntityId : name,
            group, value, active,
            Switchable.Contains(state.Domain) && state.State is not ("unavailable" or "unknown"));
    }

    private static string Climate(HomeAssistantState state)
    {
        var now = Degrees(state.Number("current_temperature"));
        var target = state.Number("temperature") is { } t ? $" → {Degrees(t)}" : "";
        return $"{now}{target} {Words(state.Text("hvac_action") ?? state.State)}".Trim();
    }

    private static string Degrees(double? value) =>
        value is { } v ? v.ToString("0.#", CultureInfo.InvariantCulture) + "°" : "";

    private static string Measure(string value, string? unit) =>
        unit is null ? Words(value) : $"{value} {unit}";

    private static string Words(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..].Replace('_', ' ');

    // The settings' entities first, so that their names win over a widget's.
    private static List<HomeEntity> Chosen(PluginContext context) =>
    [
        .. Named(context.SettingsAs<HomeSettings>().Entities
                .Concat(context.WidgetOptions.OfType<HomeWidgetOptions>().SelectMany(o => o.Entities)))
            .DistinctBy(e => e.Entity!.Trim())
    ];

    private static IEnumerable<HomeEntity> Named(IEnumerable<HomeEntity> entities) =>
        entities.Where(e => !string.IsNullOrWhiteSpace(e.Entity));

    private static IHomeAssistant Connection(PluginContext context) =>
        context.HomeAssistant ?? throw new PluginConfigurationException("connect Home Assistant on the administration page");
}
