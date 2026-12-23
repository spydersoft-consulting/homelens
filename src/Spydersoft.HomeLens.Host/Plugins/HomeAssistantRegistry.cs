using System.Net.WebSockets;
using System.Text.Json;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>Where an entity is, and whether it is a setting, a diagnostic or hidden in Home Assistant.</summary>
public sealed record EntityPlace(string? Room, bool Minor);

public delegate Task<WebSocket> HomeAssistantSocket(Uri uri, CancellationToken cancellationToken);

/// <summary>Home Assistant offers its registries of rooms, devices and entities only over its WebSocket.</summary>
internal static class HomeAssistantRegistry
{
    private const int Largest = 32 * 1024 * 1024;

    public static async Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        try
        {
            await socket.ConnectAsync(uri, cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public static async Task<IReadOnlyDictionary<string, EntityPlace>> ReadAsync(
        WebSocket socket, string token, CancellationToken cancellationToken)
    {
        await ReceiveAsync(socket, cancellationToken);
        await SendAsync(socket, new { type = "auth", access_token = token }, cancellationToken);
        if (Text(await ReceiveAsync(socket, cancellationToken), "type") != "auth_ok")
            throw new HttpRequestException("Home Assistant refused the token.");

        var rooms = (await ListAsync(socket, 1, "area", cancellationToken))
            .ToDictionary(area => Text(area, "area_id")!, area => Text(area, "name"));
        var devices = (await ListAsync(socket, 2, "device", cancellationToken))
            .ToDictionary(device => Text(device, "id")!, device => Text(device, "area_id"));

        return (await ListAsync(socket, 3, "entity", cancellationToken)).ToDictionary(
            entity => Text(entity, "entity_id")!,
            entity =>
            {
                var area = Text(entity, "area_id")
                    ?? (Text(entity, "device_id") is { } device ? devices.GetValueOrDefault(device) : null);
                return new EntityPlace(
                    area is null ? null : rooms.GetValueOrDefault(area),
                    Text(entity, "entity_category") is not null || Text(entity, "hidden_by") is not null);
            });
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static async Task<IEnumerable<JsonElement>> ListAsync(
        WebSocket socket, int id, string registry, CancellationToken cancellationToken)
    {
        await SendAsync(socket, new { id, type = $"config/{registry}_registry/list" }, cancellationToken);
        var answer = await ReceiveAsync(socket, cancellationToken);
        return answer.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Array
            ? result.EnumerateArray()
            : throw new HttpRequestException($"Home Assistant did not list its {registry} registry.");
    }

    private static Task SendAsync(WebSocket socket, object message, CancellationToken cancellationToken) =>
        socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, true, cancellationToken);

    private static async Task<JsonElement> ReceiveAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        using var message = new MemoryStream();
        var buffer = new byte[16 * 1024];
        WebSocketReceiveResult part;
        do
        {
            part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
            if (part.MessageType == WebSocketMessageType.Close || message.Length + part.Count > Largest)
                throw new HttpRequestException("Home Assistant ended the conversation.");

            message.Write(buffer, 0, part.Count);
        } while (!part.EndOfMessage);

        return JsonSerializer.Deserialize<JsonElement>(message.ToArray());
    }
}
