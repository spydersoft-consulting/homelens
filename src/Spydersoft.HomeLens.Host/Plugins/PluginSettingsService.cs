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
            if (!overridden.Contains(stored.Name) && !Hidden(stored.Name))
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
    public async Task<JsonObject> DescribeAsync(LoadedPlugin plugin, CancellationToken cancellationToken)
    {
        var properties = plugin.Instance?.SettingsType is { } type
            ? SettingsSchema.Properties(type).ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase)
            : [];

        var json = new JsonObject();
        foreach (var stored in (await StoredAsync(plugin.Id, cancellationToken)).Where(s => !Hidden(s.Name)))
        {
            var name = JsonNamingPolicy.CamelCase.ConvertName(stored.Name);
            if (!stored.Secret)
                json[name] = JsonNode.Parse(stored.Value);
            else if (properties.GetValueOrDefault(stored.Name) is { } property && !SettingsSchema.IsSecret(property))
                json[name] = Masked(property, TryRead(plugin.Id, stored));
            else
                json[name] = new JsonObject { ["set"] = true };
        }

        return json;
    }

    // A list whose items hold secrets: the rest is shown, and each secret says where it can be kept from.
    private static JsonNode? Masked(PropertyInfo property, string? stored)
    {
        var items = stored is null ? null : JsonNode.Parse(stored) as JsonArray;
        if (items is null || SettingsSchema.ItemType(property.PropertyType) is not { } type)
            return new JsonArray();

        var secrets = SettingsSchema.Properties(type).Where(SettingsSchema.IsSecret)
            .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).ToList();
        for (var index = 0; index < items.Count; index++)
        {
            if (items[index] is not JsonObject item)
                continue;

            foreach (var secret in secrets.Where(s => item[s] is not null))
                item[secret] = new JsonObject { ["set"] = true, ["keep"] = index };
        }

        return items.DeepClone();
    }

    // Puts back the secrets that the form returned as "keep what item N had".
    private static void Restore(JsonNode? value, JsonNode? previous)
    {
        if (value is not JsonArray items)
            return;

        var old = previous as JsonArray;
        foreach (var item in items.OfType<JsonObject>())
        {
            foreach (var (name, field) in item.ToList())
            {
                if (field is not JsonObject marker || marker["keep"] is not JsonValue keep ||
                    !keep.TryGetValue<int>(out var index))
                    continue;

                var kept = index >= 0 && index < old?.Count ? old[index]?[name] : null;
                item[name] = kept?.DeepClone();
            }
        }
    }

    /// <summary>Stores the properties given. One left out is unchanged; null removes it.</summary>
    /// <returns>Why nothing was saved, or null.</returns>
    public async Task<string?> SaveAsync(LoadedPlugin plugin, JsonObject values, CancellationToken cancellationToken)
    {
        if (plugin.Instance?.SettingsType is not { } type)
            return "this plugin has no settings";

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        var unknown = values.Select(v => v.Key).FirstOrDefault(name => !properties.ContainsKey(name));
        if (unknown is not null)
            return $"unknown setting '{unknown}'";

        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        var existing = await context.PluginSettings
            .Where(s => s.PluginId == plugin.Id)
            .ToDictionaryAsync(s => s.Name, cancellationToken);

        foreach (var (name, given) in values)
        {
            var property = properties[name];
            var value = given?.DeepClone();
            var current = existing.GetValueOrDefault(property.Name);
            if (value is null)
            {
                if (current is not null)
                    context.Remove(current);
                continue;
            }

            if (current is not null && SettingsSchema.HoldsSecret(property) && !SettingsSchema.IsSecret(property))
                Restore(value, JsonNode.Parse(TryRead(plugin.Id, current) ?? "null"));

            try
            {
                value.Deserialize(property.PropertyType, JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return $"wrong type for '{name}'";
            }

            if (current is null)
            {
                current = new PluginSetting { PluginId = plugin.Id, Name = property.Name, Value = "" };
                context.Add(current);
            }

            current.Secret = SettingsSchema.HoldsSecret(property);
            var text = value.ToJsonString();
            current.Value = current.Secret ? protector.Protect(text, Purpose(plugin.Id, property.Name)) : text;
        }

        await context.SaveChangesAsync(cancellationToken);
        return null;
    }

    /// <summary>Everything stored for a plugin, secrets included, spelled as its properties are.</summary>
    public async Task<JsonObject> ReadAsync(string pluginId, CancellationToken cancellationToken)
    {
        var json = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        foreach (var stored in (await StoredAsync(pluginId, cancellationToken)).Where(s => !Hidden(s.Name)))
            json[stored.Name] = JsonNode.Parse(Read(pluginId, stored));
        return json;
    }

    /// <summary>The host's secrets under one owner that can still be read.</summary>
    public async Task<IReadOnlyDictionary<string, string>> ListHiddenAsync(
        string pluginId, CancellationToken cancellationToken) =>
        (await StoredAsync(pluginId, cancellationToken))
        .Select(stored => (stored.Name, Value: TryRead(pluginId, stored)))
        .Where(s => s.Value is not null)
        .ToDictionary(s => s.Name, s => s.Value!);

    /// <summary>A secret the host keeps for a plugin, which is not one of its settings.</summary>
    public async Task<string?> GetHiddenAsync(string pluginId, string name, CancellationToken cancellationToken)
    {
        var stored = (await StoredAsync(pluginId, cancellationToken)).FirstOrDefault(s => s.Name == name);
        return stored is null ? null : TryRead(pluginId, stored);
    }

    public async Task SetHiddenAsync(string pluginId, string name, string? value, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        var current = await context.PluginSettings
            .FirstOrDefaultAsync(s => s.PluginId == pluginId && s.Name == name, cancellationToken);
        if (value is null)
        {
            if (current is not null)
                context.Remove(current);
        }
        else
        {
            if (current is null)
            {
                current = new PluginSetting { PluginId = pluginId, Name = name, Value = "" };
                context.Add(current);
            }

            current.Secret = true;
            current.Value = protector.Protect(value, Purpose(pluginId, name));
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    // No C# property can be named like this, so a form can never write one.
    private static bool Hidden(string name) => name.StartsWith('$');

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

    private string? TryRead(string pluginId, PluginSetting stored)
    {
        try
        {
            return Read(pluginId, stored);
        }
        catch (PluginConfigurationException)
        {
            return null;
        }
    }

    private static string Purpose(string pluginId, string name) => $"{pluginId}/{name}";
}
