using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Secrets;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>
/// Plugin settings from the database, with configuration (Plugins:Settings:{id}) replacing any property it names.
/// </summary>
public sealed class PluginSettingsService(
    IDbContextFactory<HomeLensDbContext> contexts, SecretProtector protector, IConfiguration configuration)
{
    public async Task<object?> LoadAsync(LoadedPlugin plugin, CancellationToken cancellationToken)
    {
        if (plugin.Instance?.SettingsType is not { } type)
            return null;

        var overrides = configuration.GetSection($"Plugins:Settings:{plugin.Id}");
        var overridden = overrides.GetChildren().Select(c => c.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var json = new JsonObject();
        foreach (var stored in await StoredAsync(plugin.Id, cancellationToken))
        {
            if (!overridden.Contains(stored.Name))
                json[stored.Name] = JsonNode.Parse(Read(plugin.Id, stored));
        }

        try
        {
            var settings = json.Deserialize(type, JsonSerializerOptions.Web)!;
            overrides.Bind(settings);
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new PluginConfigurationException("a setting has the wrong type");
        }
    }

    /// <summary>The stored settings. A secret shows only whether it is set.</summary>
    public async Task<JsonObject> DescribeAsync(string pluginId, CancellationToken cancellationToken)
    {
        var json = new JsonObject();
        foreach (var stored in await StoredAsync(pluginId, cancellationToken))
        {
            json[JsonNamingPolicy.CamelCase.ConvertName(stored.Name)] =
                stored.Secret ? new JsonObject { ["set"] = true } : JsonNode.Parse(stored.Value);
        }

        return json;
    }

    /// <summary>Stores the properties given. One left out is unchanged; null removes it.</summary>
    /// <returns>Why nothing was saved, or null.</returns>
    public async Task<string?> SaveAsync(LoadedPlugin plugin, JsonObject values, CancellationToken cancellationToken)
    {
        if (plugin.Instance?.SettingsType is not { } type)
            return "this plugin has no settings";

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var (name, value) in values)
        {
            if (!properties.TryGetValue(name, out var property))
                return $"unknown setting '{name}'";

            try
            {
                value?.Deserialize(property.PropertyType, JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return $"wrong type for '{name}'";
            }
        }

        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        var existing = await context.PluginSettings
            .Where(s => s.PluginId == plugin.Id)
            .ToDictionaryAsync(s => s.Name, cancellationToken);

        foreach (var (name, value) in values)
        {
            var property = properties[name];
            var current = existing.GetValueOrDefault(property.Name);
            if (value is null)
            {
                if (current is not null)
                    context.Remove(current);
                continue;
            }

            if (current is null)
            {
                current = new PluginSetting { PluginId = plugin.Id, Name = property.Name, Value = "" };
                context.Add(current);
            }

            current.Secret = property.IsDefined(typeof(SecretAttribute));
            var text = value.ToJsonString();
            current.Value = current.Secret ? protector.Protect(text, Purpose(plugin.Id, property.Name)) : text;
        }

        await context.SaveChangesAsync(cancellationToken);
        return null;
    }

    private async Task<List<PluginSetting>> StoredAsync(string pluginId, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.PluginSettings.AsNoTracking().Where(s => s.PluginId == pluginId)
            .ToListAsync(cancellationToken);
    }

    private string Read(string pluginId, PluginSetting stored)
    {
        if (!stored.Secret)
            return stored.Value;

        try
        {
            return protector.Unprotect(stored.Value, Purpose(pluginId, stored.Name));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            throw new PluginConfigurationException("stored secrets cannot be read with this master key");
        }
    }

    private static string Purpose(string pluginId, string name) => $"{pluginId}/{name}";
}
