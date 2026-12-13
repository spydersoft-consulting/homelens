using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTelemetry;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>
/// The connection to Home Assistant: its address and long-lived token, from configuration (HomeAssistant:Url and
/// HomeAssistant:Token) or else as saved on the administration page.
/// </summary>
public sealed class HomeAssistantService(
    PluginSettingsService settings, IConfiguration configuration, HttpClient http, TimeProvider time) : IHomeAssistant
{
    // No plugin id can start with a dollar, so no plugin shares this.
    private const string Owner = "$homeAssistant";
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private (IReadOnlyList<HomeAssistantState> States, DateTimeOffset At)? _cache;

    private sealed record Connection(Uri Url, string Token);

    private sealed record RawState(
        [property: JsonPropertyName("entity_id")] string EntityId, string State, JsonElement Attributes);

    public async Task<(string? Url, bool TokenSet)> DescribeAsync(CancellationToken cancellationToken) =>
        (await UrlAsync(cancellationToken), await TokenAsync(cancellationToken) is not null);

    public async Task<bool> ConfiguredAsync(CancellationToken cancellationToken) =>
        await ConnectionAsync(cancellationToken) is not null;

    /// <summary>Saves the address, and the token when one is given. An empty address disconnects.</summary>
    /// <returns>Why nothing was saved, or null.</returns>
    public async Task<string?> SaveAsync(string? url, string? token, CancellationToken cancellationToken)
    {
        url = url?.Trim().TrimEnd('/');
        if (!string.IsNullOrEmpty(url) && Parse(url) is null)
            return "Give an http or https address.";

        if (string.IsNullOrEmpty(url))
        {
            await settings.SetHiddenAsync(Owner, "$url", null, cancellationToken);
            await settings.SetHiddenAsync(Owner, "$token", null, cancellationToken);
        }
        else
        {
            // A saved token is never sent to an address it was not saved with.
            if (string.IsNullOrWhiteSpace(token) && url != await UrlAsync(cancellationToken))
                return "Give the token along with a new address.";

            await settings.SetHiddenAsync(Owner, "$url", url, cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
                await settings.SetHiddenAsync(Owner, "$token", token.Trim(), cancellationToken);
        }

        _cache = null;
        return null;
    }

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

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        var connection = await ConnectionAsync(cancellationToken)
            ?? throw new PluginConfigurationException("connect Home Assistant on the administration page");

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

    private async Task<string?> UrlAsync(CancellationToken cancellationToken) =>
        configuration["HomeAssistant:Url"] ?? await settings.GetHiddenAsync(Owner, "$url", cancellationToken);

    private async Task<string?> TokenAsync(CancellationToken cancellationToken) =>
        configuration["HomeAssistant:Token"] ?? await settings.GetHiddenAsync(Owner, "$token", cancellationToken);

    private async Task<Connection?> ConnectionAsync(CancellationToken cancellationToken) =>
        Parse(await UrlAsync(cancellationToken)) is { } url && await TokenAsync(cancellationToken) is { } token
            ? new Connection(url, token)
            : null;

    private static Uri? Parse(string? url) =>
        Uri.TryCreate(url?.TrimEnd('/') + "/", UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
}

public sealed record HomeAssistantUpdate(string? Url, string? Token);

public static class HomeAssistantEndpoints
{
    public static void MapHomeAssistant(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/home-assistant").RequireAuthorization(AuthSetup.AdminPolicy);

        group.MapGet("", async (HomeAssistantService home, CancellationToken cancellationToken) =>
        {
            var (url, tokenSet) = await home.DescribeAsync(cancellationToken);
            return new { url, tokenSet };
        });

        group.MapPut("", async (HomeAssistantUpdate update, HomeAssistantService home,
            CancellationToken cancellationToken) =>
            await home.SaveAsync(update.Url, update.Token, cancellationToken) is { } error
                ? Results.BadRequest(new { error })
                : Results.NoContent());

        // For the entity picker; also how the connection is tried out.
        group.MapGet("/entities", async (HomeAssistantService home, CancellationToken cancellationToken) =>
        {
            if (!await home.ConfiguredAsync(cancellationToken))
                return Results.Ok(new { entities = Array.Empty<object>(), error = (string?)null });

            try
            {
                var states = await home.StatesAsync(cancellationToken);
                return Results.Ok(new
                {
                    entities = states.OrderBy(s => s.EntityId)
                        .Select(s => new { id = s.EntityId, name = s.Text("friendly_name") ?? s.EntityId }),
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
