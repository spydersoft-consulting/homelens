using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Weather;

public sealed class WeatherSettings
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? LocationName { get; set; }

    /// <summary>"imperial" or "metric".</summary>
    [AllowedValues("imperial", "metric")]
    public string Units { get; set; } = "imperial";
}

public sealed class WeatherWidgetOptions
{
    [Display(Description = "Compact shows now and then each coming day in turn, in less room.")]
    [AllowedValues("full", "compact")]
    public string Style { get; set; } = "full";
}

public sealed record WeatherData(
    string? Location, string Unit, double Temperature, double FeelsLike, int Code, IReadOnlyList<WeatherDay> Days);

public sealed record WeatherDay(string Date, int Code, double High, double Low);

/// <summary>Weather from Open-Meteo, which needs no API key.</summary>
public sealed class WeatherPlugin : IHomeLensPlugin
{
    public Type SettingsType => typeof(WeatherSettings);

    public Type WidgetOptionsType => typeof(WeatherWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(10);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<WeatherSettings>();
        var url = ForecastUrl(settings);
        var forecast = await context.Http.GetFromJsonAsync<Forecast>(url, cancellationToken)
            ?? throw new InvalidOperationException("Open-Meteo returned nothing.");
        return ToData(settings, forecast);
    }

    public static Uri ForecastUrl(WeatherSettings settings)
    {
        if (settings is not { Latitude: { } latitude and >= -90 and <= 90, Longitude: { } longitude and >= -180 and <= 180 })
            throw new PluginConfigurationException("set a latitude and longitude");

        var unit = settings.Units.ToLowerInvariant() switch
        {
            "imperial" => "fahrenheit",
            "metric" => "celsius",
            _ => throw new PluginConfigurationException("units must be imperial or metric")
        };

        return new Uri(string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={latitude}&longitude={longitude}&current=temperature_2m,apparent_temperature,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5&temperature_unit={unit}"));
    }

    public static WeatherData ToData(WeatherSettings settings, Forecast forecast) => new(
        settings.LocationName,
        settings.Units.Equals("metric", StringComparison.OrdinalIgnoreCase) ? "°C" : "°F",
        forecast.Current.Temperature,
        forecast.Current.FeelsLike,
        forecast.Current.Code,
        [.. forecast.Daily.Time.Select((date, i) =>
            new WeatherDay(date, forecast.Daily.Code[i], forecast.Daily.High[i], forecast.Daily.Low[i]))]);
}

public sealed record Forecast(ForecastCurrent Current, ForecastDaily Daily);

public sealed record ForecastCurrent(
    [property: JsonPropertyName("temperature_2m")] double Temperature,
    [property: JsonPropertyName("apparent_temperature")] double FeelsLike,
    [property: JsonPropertyName("weather_code")] int Code);

public sealed record ForecastDaily(
    IReadOnlyList<string> Time,
    [property: JsonPropertyName("weather_code")] IReadOnlyList<int> Code,
    [property: JsonPropertyName("temperature_2m_max")] IReadOnlyList<double> High,
    [property: JsonPropertyName("temperature_2m_min")] IReadOnlyList<double> Low);
