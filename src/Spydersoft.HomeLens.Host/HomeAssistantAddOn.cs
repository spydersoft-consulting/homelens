using System.Text.Json;

namespace Spydersoft.HomeLens.Host;

/// <summary>What Home Assistant hands an add-on: a token for its own API, and the options the person filled in.</summary>
public static class HomeAssistantAddOn
{
    public static IReadOnlyDictionary<string, string?> Settings(string? supervisorToken, string optionsFile)
    {
        var settings = new Dictionary<string, string?>();
        if (string.IsNullOrEmpty(supervisorToken))
            return settings;

        settings["HomeAssistant:Url"] = "http://supervisor/core";
        settings["HomeAssistant:Token"] = supervisorToken;

        if (File.Exists(optionsFile))
        {
            using var options = JsonDocument.Parse(File.ReadAllText(optionsFile));
            if (options.RootElement.TryGetProperty("admin_password", out var password) &&
                password.GetString() is { Length: > 0 } value)
            {
                settings["Admin:Password"] = value;
            }
        }

        return settings;
    }
}
