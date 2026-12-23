using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Host.Plugins;

namespace Spydersoft.HomeLens.Host.Layouts;

/// <param name="Column">From 1, left to right.</param>
/// <param name="Row">From 1, top to bottom.</param>
public sealed record Tile(
    string Plugin, string Widget, int Column, int Row, int Width, int Height,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonObject? Options = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Scale = null);

/// <param name="From">"HH:mm"; with <paramref name="To"/>, the hours the page is for.</param>
public sealed record LayoutRequest(
    string Name, IReadOnlyList<Tile> Tiles, bool IsDefault, string? From = null, string? To = null,
    int PageSeconds = 30, int RegionSeconds = 10);

public sealed record LayoutInfo(
    Guid Id, string Name, IReadOnlyList<Tile> Tiles, bool IsDefault, string? From, string? To,
    int PageSeconds, int RegionSeconds);

public sealed record Night(string From, string To, int Brightness);

public sealed record TimeRange(string From, string To);

/// <summary>What one screen shows: its pages in order, and when it dims.</summary>
public sealed record ScreenInfo(Guid? Id, IReadOnlyList<LayoutInfo> Pages, Night? Night, string? Theme, int? Scale, string? Background,
    TimeRange? BackgroundOff, int? IdleSeconds = null);

public static class LayoutEndpoints
{
    public const int Columns = 12;
    public const int Rows = 8;
    private const int MaxTiles = 40;
    private const int MaxName = 60;
    private const int MaxOptions = 16_000;

    private static readonly JsonSerializerOptions StrictOptions =
        new(JsonSerializerOptions.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    public static void MapLayouts(this IEndpointRouteBuilder api)
    {
        api.MapGet("/screen", async (HttpContext context, IDbContextFactory<HomeLensDbContext> contexts,
                CancellationToken cancellationToken) =>
            {
                await using var database = await contexts.CreateDbContextAsync(cancellationToken);
                Device? device = null;
                if (Guid.TryParse(context.User.FindFirst(DeviceAuthenticationHandler.DeviceIdClaim)?.Value, out var id))
                    device = await database.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

                var all = await database.Layouts.AsNoTracking().OrderBy(l => l.Name).ToListAsync(cancellationToken);
                var assigned = DevicePages(device)
                    .Select(page => all.FirstOrDefault(l => l.Id == page))
                    .OfType<Layout>()
                    .ToList();
                var night = device is { NightFrom: { } from, NightTo: { } to }
                    ? new Night(from, to, device.NightBrightness)
                    : null;

                context.Response.Headers.CacheControl = "no-store";
                return new ScreenInfo(device?.Id,
                    [.. (assigned.Count > 0 ? assigned : all.Where(l => l.IsDefault)).Select(Describe)], night, device?.Theme, device?.Scale,
                    device?.Background,
                    device is { BackgroundOffFrom: { } offFrom, BackgroundOffTo: { } offTo }
                        ? new TimeRange(offFrom, offTo)
                        : null,
                    device?.IdleSeconds);
            })
            .RequireAuthorization(AuthSetup.ScreenPolicy);

        var layouts = api.MapGroup("/layouts").RequireAuthorization(AuthSetup.AdminPolicy);

        layouts.MapGet("", async (IDbContextFactory<HomeLensDbContext> contexts, CancellationToken cancellationToken) =>
        {
            await using var database = await contexts.CreateDbContextAsync(cancellationToken);
            var all = await database.Layouts.AsNoTracking().OrderBy(l => l.Name).ToListAsync(cancellationToken);
            return all.Select(Describe);
        });

        layouts.MapPost("", (LayoutRequest request, IDbContextFactory<HomeLensDbContext> contexts,
            IReadOnlyList<LoadedPlugin> plugins, PluginScheduler scheduler, CancellationToken cancellationToken) =>
            SaveAsync(null, request, contexts, plugins, scheduler, cancellationToken));

        layouts.MapPut("/{id:guid}", (Guid id, LayoutRequest request, IDbContextFactory<HomeLensDbContext> contexts,
            IReadOnlyList<LoadedPlugin> plugins, PluginScheduler scheduler, CancellationToken cancellationToken) =>
            SaveAsync(id, request, contexts, plugins, scheduler, cancellationToken));

        layouts.MapDelete("/{id:guid}", async (Guid id, IDbContextFactory<HomeLensDbContext> contexts,
            CancellationToken cancellationToken) =>
        {
            await using var database = await contexts.CreateDbContextAsync(cancellationToken);
            return await database.Layouts.Where(l => l.Id == id).ExecuteDeleteAsync(cancellationToken) > 0
                ? Results.NoContent()
                : Results.NotFound();
        });
    }

    private static async Task<IResult> SaveAsync(Guid? id, LayoutRequest request,
        IDbContextFactory<HomeLensDbContext> contexts, IReadOnlyList<LoadedPlugin> plugins,
        PluginScheduler scheduler, CancellationToken cancellationToken)
    {
        if ((Check(request) ?? CheckOptions(request, plugins)) is { } error)
            return Results.BadRequest(new { error });

        await using var database = await contexts.CreateDbContextAsync(cancellationToken);
        Layout? layout;
        if (id is null)
        {
            layout = new Layout { Id = Guid.NewGuid(), Name = "", Tiles = "" };
            database.Layouts.Add(layout);
        }
        else
        {
            layout = await database.Layouts.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
            if (layout is null)
                return Results.NotFound();
        }

        layout.Name = request.Name.Trim();
        layout.Tiles = JsonSerializer.Serialize(request.Tiles, JsonSerializerOptions.Web);
        layout.IsDefault = request.IsDefault;
        layout.From = request.From;
        layout.To = request.To;
        layout.PageSeconds = request.PageSeconds;
        layout.RegionSeconds = request.RegionSeconds;

        await database.SaveChangesAsync(cancellationToken);
        foreach (var plugin in request.Tiles.Where(t => t.Options is { Count: > 0 }).Select(t => t.Plugin).Distinct())
            scheduler.Refresh(plugin);
        return Results.Ok(Describe(layout));
    }

    private static string? Check(LayoutRequest request)
    {
        if (request.Name?.Trim() is not { Length: > 0 and <= MaxName })
            return $"Give the layout a name of up to {MaxName} characters.";
        if (!Hours(request.From, request.To))
            return "Give both times, or neither.";
        if (request.PageSeconds is < 5 or > 3600 || request.RegionSeconds is < 3 or > 3600)
            return "Give a time in seconds: at least 5 for a page and 3 for a widget.";
        if (request.Tiles is null || request.Tiles.Count > MaxTiles)
            return $"A layout holds up to {MaxTiles} widgets.";

        var fits = request.Tiles.All(t =>
            t is { Plugin.Length: > 0, Widget.Length: > 0, Column: >= 1, Row: >= 1, Width: >= 1, Height: >= 1 } &&
            t.Column + t.Width - 1 <= Columns && t.Row + t.Height - 1 <= Rows);
        if (!fits)
            return $"Every widget has to fit the {Columns} by {Rows} grid.";

        return request.Tiles.All(t => t.Scale is null or (>= 50 and <= 200)) ? null : "Give a size from 50 to 200.";
    }

    private static string? CheckOptions(LayoutRequest request, IReadOnlyList<LoadedPlugin> plugins)
    {
        foreach (var tile in request.Tiles.Where(t => t.Options is { Count: > 0 }))
        {
            // Without the plugin there is nothing to check against; its options are kept for when it returns.
            if (plugins.FirstOrDefault(p => p.Id == tile.Plugin)?.Instance is not { } plugin)
                continue;

            try
            {
                if (plugin.WidgetOptionsType is not { } type || tile.Options!.ToJsonString().Length > MaxOptions)
                    return $"'{tile.Plugin}' does not take those widget options.";

                tile.Options.Deserialize(type, StrictOptions);
            }
            catch (JsonException)
            {
                return $"A widget option of '{tile.Plugin}' is not valid.";
            }
        }

        return null;
    }

    public static IReadOnlyList<Guid> DevicePages(Device? device) =>
        string.IsNullOrEmpty(device?.Pages) ? [] : JsonSerializer.Deserialize<List<Guid>>(device.Pages) ?? [];

    /// <summary>Both "HH:mm", or both absent.</summary>
    public static bool Hours(string? from, string? to) =>
        (from is null && to is null) ||
        (TimeOnly.TryParseExact(from, "HH:mm", out _) && TimeOnly.TryParseExact(to, "HH:mm", out _));

    public static LayoutInfo Describe(Layout layout) => new(layout.Id, layout.Name,
        JsonSerializer.Deserialize<List<Tile>>(layout.Tiles, JsonSerializerOptions.Web) ?? [], layout.IsDefault,
        layout.From, layout.To, layout.PageSeconds > 0 ? layout.PageSeconds : 30,
        layout.RegionSeconds > 0 ? layout.RegionSeconds : 10);
}
