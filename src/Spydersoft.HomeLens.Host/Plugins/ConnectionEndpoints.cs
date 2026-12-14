using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTelemetry;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public sealed record ConnectionUpdate(string? Type, string? Name, JsonObject? Values);

public static class ConnectionEndpoints
{
    public static void MapConnections(
        this IEndpointRouteBuilder api, IReadOnlyList<LoadedPlugin> plugins, HttpClient http)
    {
        var group = api.MapGroup("/connections").RequireAuthorization(AuthSetup.AdminPolicy);

        group.MapGet("", async (ConnectionService connections, PluginSettingsService settings,
            CancellationToken cancellationToken) =>
        {
            var used = await UsesAsync(plugins, settings, cancellationToken);
            return Results.Ok(new
            {
                types = connections.Types.Select(t => new
                {
                    t.Id,
                    t.Name,
                    fields = SettingsSchema.Describe(t.Settings),
                    testable = t.Test is not null
                }),
                connections = (await connections.ListAsync(cancellationToken)).Select(c => new
                {
                    c.Id,
                    c.Type,
                    c.Name,
                    values = Shown(connections, c),
                    usedBy = used.Where(u => u.Id == c.Id).Select(u => u.Plugin).Distinct()
                })
            });
        });

        group.MapPost("", async (ConnectionUpdate update, ConnectionService connections, PluginScheduler scheduler,
            CancellationToken cancellationToken) =>
        {
            var (id, error) = await connections.SaveAsync(
                null, update.Type, update.Name, update.Values ?? [], cancellationToken);
            if (error is not null)
                return Results.BadRequest(new { error });

            Refresh(plugins, scheduler);
            return Results.Ok(new { id });
        });

        group.MapPut("/{id}", async (string id, ConnectionUpdate update, ConnectionService connections,
            PluginScheduler scheduler, CancellationToken cancellationToken) =>
        {
            var (_, error) = await connections.SaveAsync(id, null, update.Name, update.Values ?? [], cancellationToken);
            if (error is not null)
                return Results.BadRequest(new { error });

            Refresh(plugins, scheduler);
            return Results.NoContent();
        });

        group.MapDelete("/{id}", async (string id, ConnectionService connections, PluginSettingsService settings,
            PluginScheduler scheduler, CancellationToken cancellationToken) =>
        {
            var users = (await UsesAsync(plugins, settings, cancellationToken))
                .Where(u => u.Id == id).Select(u => u.Plugin).Distinct().ToList();
            if (users.Count > 0)
                return Results.BadRequest(new { error = $"Still used by {string.Join(", ", users)}." });

            await connections.DeleteAsync(id, cancellationToken);
            Refresh(plugins, scheduler);
            return Results.NoContent();
        });

        group.MapPost("/{id}/test", async (string id, ConnectionService connections,
            CancellationToken cancellationToken) =>
        {
            var connection = (await connections.ListAsync(cancellationToken)).FirstOrDefault(c => c.Id == id);
            if (connection is null || connections.Types.FirstOrDefault(t => t.Id == connection.Type)?.Test is not { } test)
                return Results.NotFound();

            return Results.Ok(await TryAsync(test, connection, http, cancellationToken));
        });
    }

    private static async Task<object> TryAsync(
        Func<PluginConnection, HttpClient, CancellationToken, Task> test, PluginConnection connection, HttpClient http,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            using (SuppressInstrumentationScope.Begin())
            {
                await test(connection, http, timeout.Token);
            }

            return new { ok = true, message = "Connected." };
        }
        catch (Exception ex) when (ex is PluginConfigurationException or HttpRequestException or JsonException ||
                                   ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            var message = ex switch
            {
                PluginConfigurationException => ex.Message,
                HttpRequestException { StatusCode: { } status } => $"It answered {(int)status} {status}.",
                HttpRequestException => "Could not connect.",
                OperationCanceledException => "Timed out.",
                _ => "Unexpected reply, check the address."
            };
            return new { ok = false, message };
        }
    }

    // A secret shows only whether it is set; so does everything of a type that is no longer known.
    private static JsonObject Shown(ConnectionService connections, PluginConnection connection)
    {
        var open = connections.Types.FirstOrDefault(t => t.Id == connection.Type) is { } type
            ? SettingsSchema.Properties(type.Settings).Where(p => !SettingsSchema.IsSecret(p)).Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

        return new JsonObject(connection.Values.Select(v => KeyValuePair.Create(v.Key,
            open.Contains(v.Key) ? (JsonNode?)JsonValue.Create(v.Value) : new JsonObject { ["set"] = true })));
    }

    private static async Task<List<(string Id, string Plugin)>> UsesAsync(
        IReadOnlyList<LoadedPlugin> plugins, PluginSettingsService settings, CancellationToken cancellationToken)
    {
        var uses = new List<(string, string)>();
        foreach (var plugin in plugins.Where(p => p.Instance is not null))
        {
            try
            {
                var loaded = await settings.LoadAsync(plugin, cancellationToken);
                uses.AddRange(ConnectionService.References(loaded)
                    .Select(r => (r.Id, plugin.Manifest?.Name ?? plugin.Id)));
            }
            catch (PluginConfigurationException)
            {
                // Settings that cannot be read name nothing.
            }
        }

        return uses;
    }

    private static void Refresh(IReadOnlyList<LoadedPlugin> plugins, PluginScheduler scheduler)
    {
        foreach (var plugin in plugins.Where(p => p.Instance is not null))
            scheduler.Refresh(plugin.Id);
    }
}
