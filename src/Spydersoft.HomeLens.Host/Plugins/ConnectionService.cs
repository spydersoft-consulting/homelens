using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public sealed class WebApiConnection
{
    [DataType(DataType.Url)]
    [Display(Name = "Address")]
    public string? Url { get; set; }

    [Secret]
    [Display(Description = "A bearer token, or a scheme and its value.")]
    public string? Token { get; set; }

    [Display(Description = "For user and password sign-in.")]
    public string? Account { get; set; }

    [Secret]
    public string? Password { get; set; }

    [Display(Name = "Header name", Description = "For services that take a key in a header of their own.")]
    public string? HeaderName { get; set; }

    [Secret]
    [Display(Name = "Header value")]
    public string? HeaderValue { get; set; }

    [Display(Description = "Mimir's X-Scope-OrgID, if it needs one.")]
    public string? Tenant { get; set; }
}

public sealed class GrafanaConnection
{
    [DataType(DataType.Url)]
    [Display(Name = "Address", Description = "Grafana's own, such as https://grafana.example.com.")]
    public string? Url { get; set; }

    [Secret]
    [Display(Name = "Service account token", Description = "The Viewer role is enough.")]
    public string? Token { get; set; }
}

public sealed class HomeAssistantConnection
{
    [DataType(DataType.Url)]
    [Display(Name = "Address", Description = "Such as http://homeassistant.local:8123.")]
    public string? Url { get; set; }

    [Secret]
    [Display(Name = "Long-lived access token")]
    public string? Token { get; set; }
}

public sealed class NuGetFeedConnection
{
    [DataType(DataType.Url)]
    [Display(Name = "Address", Description = "The feed's service index, such as https://api.nuget.org/v3/index.json.")]
    public string? Url { get; set; }

    [Display(Name = "User", Description = "For a private feed that wants one with its token.")]
    public string? Account { get; set; }

    [Secret]
    [Display(Name = "Token or password", Description = "Only for a private feed.")]
    public string? Token { get; set; }
}

public sealed class GoogleConnection
{
    [Display(Name = "Client ID", Description = "Of an OAuth client of type web application, with the APIs your plugins use enabled.")]
    public string? ClientId { get; set; }

    [Secret]
    [Display(Name = "Client secret")]
    public string? ClientSecret { get; set; }
}

public sealed class OAuth2Connection
{
    [DataType(DataType.Url)]
    [Display(Name = "Address", Description = "Of the API to call.")]
    public string? Url { get; set; }

    [DataType(DataType.Url)]
    [Display(Name = "Sign-in server", Description = "The OpenID Connect issuer, such as https://auth.example.com.")]
    public string? Authority { get; set; }

    [Display(Name = "Client ID", Description = "Of a client allowed the authorization code flow with PKCE.")]
    public string? ClientId { get; set; }

    [Secret]
    [Display(Name = "Client secret")]
    public string? ClientSecret { get; set; }

    [Display(Name = "Extra scopes", Description = "Separated by spaces, besides those the plugins ask for.")]
    public string? Scopes { get; set; }
}

/// <summary>
/// The services and credentials that plugins share. Each is one encrypted row, so that its name, address and secrets
/// are stored together.
/// </summary>
public sealed class ConnectionService(PluginSettingsService settings, OAuthService oauth, IReadOnlyList<LoadedPlugin> plugins)
{
    public const string HomeAssistant = "home-assistant";
    public const string NuGetFeed = "nuget-feed";

    // No plugin id can start with a dollar, so no plugin shares these.
    private const string Owner = "$connections";
    private const string LegacyHomeAssistant = "$homeAssistant";

    private sealed record Stored(string Type, string Name, Dictionary<string, string> Values);

    public IReadOnlyList<ConnectionType> Types { get; } =
    [
        .. new[]
            {
                new ConnectionType(PluginConnection.WebApi, "Web API", typeof(WebApiConnection))
                {
                    Test = TestWebApiAsync
                },
                new ConnectionType(PluginConnection.Grafana, "Grafana", typeof(GrafanaConnection))
                {
                    Test = TestGrafanaAsync
                },
                new ConnectionType(HomeAssistant, "Home Assistant", typeof(HomeAssistantConnection))
                {
                    Test = TestHomeAssistantAsync
                },
                new ConnectionType(NuGetFeed, "Plugin feed (NuGet)", typeof(NuGetFeedConnection))
                {
                    Test = PluginFeeds.TestAsync
                },
                new ConnectionType(PluginConnection.Google, "Google account", typeof(GoogleConnection))
                {
                    // Without these Google gives no refresh token, or none the second time.
                    OAuth = new OAuthProvider(
                        new Uri("https://accounts.google.com/o/oauth2/v2/auth"),
                        new Uri("https://oauth2.googleapis.com/token"),
                        new Dictionary<string, string> { ["access_type"] = "offline", ["prompt"] = "consent" }),
                    Test = (connection, _, _) => connection.AccessToken is null
                        ? throw new PluginConfigurationException("Connect the account first.")
                        : Task.CompletedTask
                }
,
                new ConnectionType(PluginConnection.OAuth2, "OpenID Connect sign-in", typeof(OAuth2Connection))
                {
                    Test = (connection, _, _) => connection.AccessToken is null
                        ? throw new PluginConfigurationException("Connect the account first.")
                        : Task.CompletedTask
                }
            }
            .Concat(plugins.Where(p => p.Instance is not null).SelectMany(p => p.Instance!.ConnectionTypes))
            .DistinctBy(t => t.Id)
    ];

    public async Task<IReadOnlyList<PluginConnection>> ListAsync(CancellationToken cancellationToken) =>
    [
        .. (await settings.ListHiddenAsync(Owner, cancellationToken))
            .Select(row =>
            {
                var stored = JsonSerializer.Deserialize<Stored>(row.Value, JsonSerializerOptions.Web)!;
                return new PluginConnection(row.Key, stored.Type, stored.Name, stored.Values);
            })
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
    ];

    /// <summary>Creates a connection, or changes the values given; null empties one.</summary>
    /// <returns>The id, or why nothing was saved.</returns>
    public async Task<(string? Id, string? Error)> SaveAsync(
        string? id, string? type, string? name, JsonObject values, CancellationToken cancellationToken)
    {
        var all = await ListAsync(cancellationToken);
        var current = all.FirstOrDefault(c => c.Id == id);
        if (id is not null && current is null)
            return (null, "That connection is gone.");

        if (Types.FirstOrDefault(t => t.Id == (current?.Type ?? type)) is not { } kind)
            return (null, "Unknown kind of connection.");
        if (current is null && kind.Id == HomeAssistant && all.Any(c => c.Type == HomeAssistant))
            return (null, "There is already a Home Assistant connection.");

        name = (name ?? current?.Name)?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 60)
            return (null, "Give a name of up to 60 characters.");

        var properties = SettingsSchema.Properties(kind.Settings)
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in current?.Values ?? new Dictionary<string, string>())
            merged[key] = value;

        var moved = false;
        foreach (var (key, value) in values)
        {
            if (!properties.TryGetValue(key, out var property))
                return (null, $"Unknown value '{key}'.");

            var text = value?.ToString().Trim() ?? "";
            if (IsAddress(property))
            {
                text = text.TrimEnd('/');
                if (text.Length > 0 &&
                    !(Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
                    return (null, "Give an http or https address.");
                moved |= current is not null && merged.GetValueOrDefault(property.Name, "") != text;
            }

            var stored = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            if (text.Length == 0)
                merged.Remove(stored);
            else
                merged[stored] = text;
        }

        // A saved secret is never sent to an address it was not saved with.
        var given = values.Select(v => v.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (moved && properties.Values.Any(p =>
                SettingsSchema.IsSecret(p) && merged.ContainsKey(p.Name) && !given.Contains(p.Name)))
            return (null, "Enter the secrets again along with a new address.");

        id = current?.Id ?? NewId();
        // Consent given to one client is no use to another, nor may its token follow a new address.
        if (current is not null && new[] { "clientId", "url", "authority" }.Any(k =>
                current.Values.GetValueOrDefault(k) != merged.GetValueOrDefault(k)))
            await oauth.DisconnectAsync(TokenOwner(id), cancellationToken);
        await StoreAsync(id, new Stored(kind.Id, name, merged), cancellationToken);
        return (id, null);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        await oauth.DisconnectAsync(TokenOwner(id), cancellationToken);
        await settings.SetHiddenAsync(Owner, id, null, cancellationToken);
    }

    /// <summary>The connections a settings object names, keyed by id, signed in where their type does that.</summary>
    public async Task<IReadOnlyDictionary<string, PluginConnection>> ForAsync(
        object? pluginSettings, CancellationToken cancellationToken)
    {
        var named = References(pluginSettings).ToHashSet();
        if (named.Count == 0)
            return new Dictionary<string, PluginConnection>();

        var found = new Dictionary<string, PluginConnection>();
        foreach (var connection in (await ListAsync(cancellationToken)).Where(c => named.Contains((c.Id, c.Type))))
            found[connection.Id] = await SignedInAsync(connection, cancellationToken);
        return found;
    }

    public async Task<PluginConnection> SignedInAsync(
        PluginConnection connection, CancellationToken cancellationToken) =>
        await AuthorizationAsync(connection, cancellationToken) is { } request
            ? connection with
            {
                AccessToken = await oauth.AccessTokenAsync(TokenOwner(connection.Id), request, cancellationToken)
            }
            : connection;

    public bool SignsIn(ConnectionType type) => type.OAuth is not null || type.Id == PluginConnection.OAuth2;

    /// <summary>What to ask the provider for, or null for a type without accounts or a client not filled in.</summary>
    public async Task<OAuthRequest?> AuthorizationAsync(PluginConnection connection, CancellationToken cancellationToken)
    {
        if (connection["clientId"] is not { } client || connection["clientSecret"] is not { } secret)
            return null;

        if (connection.Type == PluginConnection.OAuth2)
        {
            if (connection["authority"] is not { } authority)
                return null;

            var (authorization, token) = await oauth.DiscoverAsync(authority, cancellationToken);
            // Without offline_access there is no refresh token to keep.
            var scopes = Scopes(connection.Type)
                .Concat(connection["scopes"]?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [])
                .Append("offline_access");
            return new OAuthRequest(authorization, token, client, secret, [.. scopes.Distinct()]);
        }

        return Types.FirstOrDefault(t => t.Id == connection.Type)?.OAuth is { } provider
            ? new OAuthRequest(provider.AuthorizationEndpoint, provider.TokenEndpoint, client, secret,
                Scopes(connection.Type), provider.Parameters)
            : null;
    }

    /// <summary>Everything the loaded plugins say they need from accounts of a type.</summary>
    public IReadOnlyList<string> Scopes(string type) =>
    [
        .. plugins.Select(p => p.Instance?.SettingsType).OfType<Type>()
            .SelectMany(SettingsSchema.Properties)
            .SelectMany(p => SettingsSchema.ItemType(p.PropertyType) is { } item ? SettingsSchema.Properties(item) : [p])
            .Select(p => p.GetCustomAttribute<ConnectionAttribute>())
            .Where(a => a?.Types.Contains(type) == true)
            .SelectMany(a => a!.Scopes)
            .Distinct()
    ];

    public Task<bool> ConnectedAsync(string id, CancellationToken cancellationToken) =>
        oauth.ConnectedAsync(TokenOwner(id), cancellationToken);

    public string BeginConsent(string id, OAuthRequest request, string redirectUri) =>
        oauth.Begin(TokenOwner(id), request, redirectUri);

    public Task DisconnectAsync(string id, CancellationToken cancellationToken) =>
        oauth.DisconnectAsync(TokenOwner(id), cancellationToken);

    private static string TokenOwner(string id) => $"{Owner}/{id}";

    public static IEnumerable<(string Id, string Type)> References(object? pluginSettings)
    {
        if (pluginSettings is null)
            yield break;

        foreach (var property in SettingsSchema.Properties(pluginSettings.GetType()))
        {
            var value = property.GetValue(pluginSettings);
            if (property.GetCustomAttribute<ConnectionAttribute>() is { } connection)
            {
                if (value is string id)
                {
                    foreach (var type in connection.Types)
                        yield return (id, type);
                }
            }
            else if (SettingsSchema.ItemType(property.PropertyType) is not null &&
                     value is System.Collections.IEnumerable items)
            {
                foreach (var reference in items.Cast<object?>().SelectMany(References))
                    yield return reference;
            }
        }
    }

    /// <summary>
    /// Turns addresses and credentials that were saved in plugin settings into connections. A setting moves when the
    /// plugin now asks for a connection in its place, and its names match those of the connection's type.
    /// </summary>
    public async Task MigrateAsync(ILogger logger, CancellationToken cancellationToken)
    {
        await MigrateHomeAssistantAsync(cancellationToken);
        foreach (var plugin in plugins.Where(p => p.Instance?.SettingsType is not null))
        {
            try
            {
                await MigratePluginAsync(plugin, cancellationToken);
            }
            catch (Exception ex) when (ex is PluginConfigurationException or JsonException)
            {
                logger.LogWarning("The settings of {Plugin} could not be moved to connections: {Reason}",
                    plugin.Id, ex.Message);
            }
        }
    }

    private async Task MigratePluginAsync(LoadedPlugin plugin, CancellationToken cancellationToken)
    {
        var saved = await settings.ReadAsync(plugin.Id, cancellationToken);
        var type = plugin.Instance!.SettingsType!;
        var fallback = plugin.Manifest?.Name ?? plugin.Id;
        foreach (var property in SettingsSchema.Properties(type))
        {
            if (property.GetCustomAttribute<ConnectionAttribute>() is { } direct)
            {
                var moved = await MoveAsync(saved, property, direct, fallback, type, cancellationToken);
                if (moved.Count == 0)
                    continue;

                await settings.SaveAsync(plugin,
                    new JsonObject { [property.Name] = saved[property.Name]!.DeepClone() }, cancellationToken);
                foreach (var name in moved)
                    await settings.SetHiddenAsync(plugin.Id, name, null, cancellationToken);
            }
            else if (SettingsSchema.ItemType(property.PropertyType) is { } itemType &&
                     saved[property.Name] is JsonArray items)
            {
                var changed = false;
                foreach (var item in items.OfType<JsonObject>())
                    changed |= await MoveItemAsync(item, itemType, fallback, cancellationToken);

                if (changed)
                    await settings.SaveAsync(plugin, new JsonObject { [property.Name] = items.DeepClone() },
                        cancellationToken);
            }
        }
    }

    private async Task<bool> MoveItemAsync(
        JsonObject item, Type itemType, string fallback, CancellationToken cancellationToken)
    {
        var changed = false;
        foreach (var property in SettingsSchema.Properties(itemType))
        {
            if (property.GetCustomAttribute<ConnectionAttribute>() is not { } connection)
                continue;

            // Saved items are spelled as the form sends them.
            var named = new JsonObject(item.Select(v => KeyValuePair.Create(v.Key, v.Value?.DeepClone())),
                new JsonNodeOptions { PropertyNameCaseInsensitive = true });
            var moved = await MoveAsync(named, property, connection, named["name"]?.ToString() ?? fallback, itemType,
                cancellationToken);
            if (moved.Count == 0)
                continue;

            foreach (var key in item.Select(v => v.Key)
                         .Where(k => moved.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList())
                item.Remove(key);
            item[JsonNamingPolicy.CamelCase.ConvertName(property.Name)] = named[property.Name]!.DeepClone();
            changed = true;
        }

        return changed;
    }

    // Puts the connection's id in the target, and returns the names the target no longer needs.
    private async Task<List<string>> MoveAsync(
        JsonObject target, PropertyInfo property, ConnectionAttribute connection, string name, Type owner,
        CancellationToken cancellationToken)
    {
        if (target[property.Name] is not null || Types.FirstOrDefault(t => t.Id == connection.Type) is not { } kind)
            return [];

        var fields = SettingsSchema.Properties(kind.Settings).ToList();
        var values = new Dictionary<string, string>();
        foreach (var field in fields)
        {
            if (target[field.Name]?.ToString() is { Length: > 0 } value)
                values[JsonNamingPolicy.CamelCase.ConvertName(field.Name)] = value;
        }

        if (!fields.Any(f => IsAddress(f) && values.ContainsKey(JsonNamingPolicy.CamelCase.ConvertName(f.Name))))
            return [];

        var same = (await ListAsync(cancellationToken)).FirstOrDefault(c =>
            c.Type == kind.Id && c.Values.Count == values.Count && values.All(v => c[v.Key] == v.Value));
        var id = same?.Id ?? NewId();
        if (same is null)
        {
            await StoreAsync(id, new Stored(kind.Id, name.Length > 60 ? name[..60] : name, values),
                cancellationToken);
        }

        target[property.Name] = id;
        var kept = SettingsSchema.Properties(owner).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. fields.Select(f => f.Name).Where(f => !kept.Contains(f))];
    }

    private async Task MigrateHomeAssistantAsync(CancellationToken cancellationToken)
    {
        var url = await settings.GetHiddenAsync(LegacyHomeAssistant, "$url", cancellationToken);
        if (url is null)
            return;

        var values = new Dictionary<string, string> { ["url"] = url };
        if (await settings.GetHiddenAsync(LegacyHomeAssistant, "$token", cancellationToken) is { } token)
            values["token"] = token;

        if ((await ListAsync(cancellationToken)).All(c => c.Type != HomeAssistant))
        {
            await StoreAsync(NewId(), new Stored(HomeAssistant, "Home Assistant", values), cancellationToken);
        }

        await settings.SetHiddenAsync(LegacyHomeAssistant, "$url", null, cancellationToken);
        await settings.SetHiddenAsync(LegacyHomeAssistant, "$token", null, cancellationToken);
    }

    public static bool IsAddress(PropertyInfo property) =>
        property.GetCustomAttribute<DataTypeAttribute>()?.DataType == DataType.Url;

    private static string NewId() => Guid.NewGuid().ToString("N");

    private Task StoreAsync(string id, Stored stored, CancellationToken cancellationToken) =>
        settings.SetHiddenAsync(Owner, id, JsonSerializer.Serialize(stored, JsonSerializerOptions.Web),
            cancellationToken);

    // Any answer but a refusal shows the service is there; its root need not serve anything.
    private static async Task TestWebApiAsync(
        PluginConnection connection, HttpClient http, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, connection.Address());
        connection.Authorize(request);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            response.EnsureSuccessStatusCode();
    }

    private static async Task TestGrafanaAsync(
        PluginConnection connection, HttpClient http, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, connection.Address("api/org"));
        connection.Authorize(request);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static async Task TestHomeAssistantAsync(
        PluginConnection connection, HttpClient http, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, connection.Address("api/"));
        connection.Authorize(request);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
