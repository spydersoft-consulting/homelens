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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonObject? Options = null);

public sealed record LayoutRequest(string Name, IReadOnlyList<Tile> Tiles, bool IsDefault);

public sealed record LayoutInfo(Guid Id, string Name, IReadOnlyList<Tile> Tiles, bool IsDefault);

public static class LayoutEndpoints
{
    public const int Columns = 12;
    public const int Rows = 8;
    private const int MaxTiles = 40;
    private const int MaxName = 60;
    private const int MaxOptions = 4000;

    private static readonly JsonSerializerOptions StrictOptions =
        new(JsonSerializerOptions.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    public static void MapLayouts(this IEndpointRouteBuilder api)
    {
        // The layout for whoever asks: a screen's assigned one, else the default. No content means arrange everything.
        api.MapGet("/layout", async (HttpContext context, IDbContextFactory<HomeLensDbContext> contexts,
                CancellationToken cancellationToken) =>
            {
                await using var database = await contexts.CreateDbContextAsync(cancellationToken);
                Layout? layout = null;
                if (Guid.TryParse(context.User.FindFirst(DeviceAuthenticationHandler.DeviceIdClaim)?.Value, out var id))
                {
                    layout = await database.Devices.Where(d => d.Id == id)
                        .Join(database.Layouts, d => d.LayoutId, l => l.Id, (_, l) => l)
                        .FirstOrDefaultAsync(cancellationToken);
                }

                layout ??= await database.Layouts.FirstOrDefaultAsync(l => l.IsDefault, cancellationToken);
                context.Response.Headers.CacheControl = "no-store";
                return layout is null ? Results.NoContent() : Results.Ok(Describe(layout));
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
            IReadOnlyList<LoadedPlugin> plugins, CancellationToken cancellationToken) =>
            SaveAsync(null, request, contexts, plugins, cancellationToken));

        layouts.MapPut("/{id:guid}", (Guid id, LayoutRequest request, IDbContextFactory<HomeLensDbContext> contexts,
            IReadOnlyList<LoadedPlugin> plugins, CancellationToken cancellationToken) =>
            SaveAsync(id, request, contexts, plugins, cancellationToken));

        layouts.MapDelete("/{id:guid}", async (Guid id, IDbContextFactory<HomeLensDbContext> contexts,
            CancellationToken cancellationToken) =>
        {
            await using var database = await contexts.CreateDbContextAsync(cancellationToken);
            await database.Devices.Where(d => d.LayoutId == id)
                .ExecuteUpdateAsync(d => d.SetProperty(x => x.LayoutId, (Guid?)null), cancellationToken);
            return await database.Layouts.Where(l => l.Id == id).ExecuteDeleteAsync(cancellationToken) > 0
                ? Results.NoContent()
                : Results.NotFound();
        });
    }

    private static async Task<IResult> SaveAsync(Guid? id, LayoutRequest request,
        IDbContextFactory<HomeLensDbContext> contexts, IReadOnlyList<LoadedPlugin> plugins,
        CancellationToken cancellationToken)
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
        if (request.IsDefault)
        {
            foreach (var other in await database.Layouts.Where(l => l.IsDefault && l.Id != layout.Id)
                         .ToListAsync(cancellationToken))
                other.IsDefault = false;
        }

        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(Describe(layout));
    }

    private static string? Check(LayoutRequest request)
    {
        if (request.Name?.Trim() is not { Length: > 0 and <= MaxName })
            return $"Give the layout a name of up to {MaxName} characters.";
        if (request.Tiles is null || request.Tiles.Count > MaxTiles)
            return $"A layout holds up to {MaxTiles} widgets.";

        var fits = request.Tiles.All(t =>
            t is { Plugin.Length: > 0, Widget.Length: > 0, Column: >= 1, Row: >= 1, Width: >= 1, Height: >= 1 } &&
            t.Column + t.Width - 1 <= Columns && t.Row + t.Height - 1 <= Rows);
        return fits ? null : $"Every widget has to fit the {Columns} by {Rows} grid.";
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

    private static LayoutInfo Describe(Layout layout) => new(layout.Id, layout.Name,
        JsonSerializer.Deserialize<List<Tile>>(layout.Tiles, JsonSerializerOptions.Web) ?? [], layout.IsDefault);
}
