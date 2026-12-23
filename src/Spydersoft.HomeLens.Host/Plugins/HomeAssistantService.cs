using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTelemetry;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>
/// The connection to Home Assistant: its address and long-lived token, from configuration (HomeAssistant:Url and
/// HomeAssistant:Token) or else the Home Assistant connection.
/// </summary>
public sealed class HomeAssistantService(
    ConnectionService connections, IConfiguration configuration, HttpClient http, TimeProvider time,
    HomeAssistantSocket socket, ILogger<HomeAssistantService> logger) : IHomeAssistant
{
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private (IReadOnlyList<HomeAssistantState> States, DateTimeOffset At)? _cache;

    private sealed record Connection(Uri Url, string Token);

    private sealed record RawState(
        [property: JsonPropertyName("entity_id")] string EntityId, string State, JsonElement Attributes);

    public async Task<bool> ConfiguredAsync(CancellationToken cancellationToken) =>
        await ConnectionAsync(cancellationToken) is not null;

    public async Task<IReadOnlyList<HomeAssistantState>> StatesAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_cache is { } cache && time.GetUtcNow() - cache.At < Fresh)
                return cache.States;

            using var response = await SendAsync(HttpMethod.Get, "api/states", null, cancellationToken);
            var raw = await response.Content.ReadFromJsonAsync<List<RawState>>(JsonSerializerOptions.Web, cancellationToken);
            IReadOnlyList<HomeAssistantState> states =
                [.. (raw ?? []).Select(s => new HomeAssistantState(s.EntityId, s.State, s.Attributes))];
            _cache = (states, time.GetUtcNow());
            return states;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(byte[] Content, string ContentType)> CameraAsync(string entity, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            HttpMethod.Get, $"api/camera_proxy/{Uri.EscapeDataString(entity)}", null, cancellationToken);
        var type = response.Content.Headers.ContentType?.MediaType;
        return type?.StartsWith("image/", StringComparison.Ordinal) == true
            ? (await response.Content.ReadAsByteArrayAsync(cancellationToken), type)
            : throw new HttpRequestException("Not an image.");
    }

    public async Task CallAsync(string domain, string service, string entityId, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Post,
            $"api/services/{Uri.EscapeDataString(domain)}/{Uri.EscapeDataString(service)}",
            JsonContent.Create(new Dictionary<string, string> { ["entity_id"] = entityId }), cancellationToken);
        _cache = null;
    }

    /// <summary>Empty when Home Assistant will not say, so entities can still be chosen.</summary>
    public async Task<IReadOnlyDictionary<string, EntityPlace>> PlacesAsync(CancellationToken cancellationToken)
    {
        var connection = await ConnectionAsync(cancellationToken)
            ?? throw new PluginConfigurationException("add a Home Assistant connection on the administration page");
        var address = new UriBuilder(new Uri(connection.Url, "api/websocket"));
        address.Scheme = address.Scheme == Uri.UriSchemeHttps ? Uri.UriSchemeWss : Uri.UriSchemeWs;

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            using var open = await socket(address.Uri, limit.Token);
            return await HomeAssistantRegistry.ReadAsync(open, connection.Token, limit.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
            && ex is WebSocketException or HttpRequestException or JsonException or OperationCanceledException
                or ArgumentException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Home Assistant did not list its rooms");
            return new Dictionary<string, EntityPlace>();
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        var connection = await ConnectionAsync(cancellationToken)
            ?? throw new PluginConfigurationException("add a Home Assistant connection on the administration page");

        using var request = new HttpRequestMessage(method, new Uri(connection.Url, path)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.Token);
        using (SuppressInstrumentationScope.Begin())
        {
            var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                throw new PluginConfigurationException("Home Assistant refused the token");

            response.EnsureSuccessStatusCode();
            return response;
        }
    }

    private async Task<Connection?> ConnectionAsync(CancellationToken cancellationToken)
    {
        var saved = (await connections.ListAsync(cancellationToken))
            .FirstOrDefault(c => c.Type == ConnectionService.HomeAssistant);
        var token = configuration["HomeAssistant:Token"] ?? saved?["token"];
        return Parse(configuration["HomeAssistant:Url"] ?? saved?["url"]) is { } url && token is not null
            ? new Connection(url, token)
            : null;
    }

    private static Uri? Parse(string? url) =>
        Uri.TryCreate(url?.TrimEnd('/') + "/", UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
}

public static class HomeAssistantEndpoints
{
    public static void MapHomeAssistant(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/home-assistant").RequireAuthorization(AuthSetup.AdminPolicy);

        // For the entity picker.
        group.MapGet("/entities", async (HomeAssistantService home, CancellationToken cancellationToken) =>
        {
            if (!await home.ConfiguredAsync(cancellationToken))
                return Results.Ok(new { entities = Array.Empty<object>(), error = (string?)null });

            try
            {
                var states = await home.StatesAsync(cancellationToken);
                var places = await home.PlacesAsync(cancellationToken);
                return Results.Ok(new
                {
                    entities = states.OrderBy(s => s.EntityId).Select(s =>
                    {
                        var place = places.GetValueOrDefault(s.EntityId);
                        return new
                        {
                            id = s.EntityId,
                            name = s.Text("friendly_name") ?? s.EntityId,
                            room = place?.Room,
                            minor = place?.Minor ?? false
                        };
                    }),
                    error = (string?)null
                });
            }
            catch (Exception ex) when (ex is PluginConfigurationException or HttpRequestException or JsonException
                                           or TaskCanceledException)
            {
                var error = ex is PluginConfigurationException ? ex.Message : "Home Assistant did not answer";
                return Results.Ok(new { entities = Array.Empty<object>(), error = (string?)error });
            }
        });
    }
}
