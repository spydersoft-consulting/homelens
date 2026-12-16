using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Host.Layouts;
using Spydersoft.HomeLens.Host.Plugins;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Screens;

/// <param name="Level">info (the default) or alert.</param>
/// <param name="Seconds">How long it stays; a minute by default.</param>
/// <param name="Timer">Counts down this many seconds.</param>
/// <param name="Camera">A Home Assistant camera entity.</param>
/// <param name="Screen">The name or id of one screen; every screen when unset.</param>
public sealed record NoticeRequest(
    string Title, string? Message = null, string? Level = null, int? Seconds = null, int? Timer = null,
    string? Camera = null, string? Screen = null);

/// <param name="Action">show, schedule, sleep or wake.</param>
public sealed record ScreenCommand(string Action, Guid? Screen = null, Guid? Page = null);

/// <summary>Notices that take over the screens, and control of them from elsewhere.</summary>
public static class ScreenEndpoints
{
    public const string KeyHeader = "X-HomeLens-Key";
    private const string Owner = "$events";
    private const string KeyName = "$keyHash";
    private const int Day = 86_400;
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    public static void MapScreens(this IEndpointRouteBuilder api)
    {
        api.MapGet("/screen/events", (HttpContext context, ScreenHub hub, DeviceStore devices,
                IHostApplicationLifetime lifetime) =>
            {
                Guid? device = Guid.TryParse(context.User.FindFirst(DeviceAuthenticationHandler.DeviceIdClaim)?.Value,
                    out var id) ? id : null;
                return TypedResults.ServerSentEvents(
                    Events(hub, devices, device, lifetime.ApplicationStopping, context.RequestAborted));
            })
            .RequireAuthorization(AuthSetup.ScreenPolicy);

        // A screen that people may touch wakes itself.
        api.MapPost("/screen/wake", async (HttpContext context, ScreenHub hub, DeviceStore devices,
                CancellationToken cancellationToken) =>
            {
                if (!Guid.TryParse(context.User.FindFirst(DeviceAuthenticationHandler.DeviceIdClaim)?.Value, out var id) ||
                    await devices.FindAsync(id, cancellationToken) is not { CanInteract: true })
                    return Results.Forbid();

                hub.Sleep(id, false);
                return Results.NoContent();
            })
            .RequireAuthorization(AuthSetup.ScreenPolicy);

        // Automations have the key; people are signed in. Checked here because either will do.
        api.MapPost("/notices", async (NoticeRequest request, HttpContext context, ScreenHub hub,
                TimeProvider time, IDbContextFactory<HomeLensDbContext> contexts, CancellationToken cancellationToken) =>
            {
                if (!await MayAsync(context, AuthSetup.AdminPolicy, cancellationToken))
                    return Results.Unauthorized();
                if (Check(request) is { } error)
                    return Results.BadRequest(new { error });

                Guid? screen = null;
                if (!string.IsNullOrWhiteSpace(request.Screen))
                {
                    await using var database = await contexts.CreateDbContextAsync(cancellationToken);
                    var all = await database.Devices.AsNoTracking().ToListAsync(cancellationToken);
                    screen = all.FirstOrDefault(d => d.Id.ToString() == request.Screen ||
                        string.Equals(d.Name, request.Screen, StringComparison.OrdinalIgnoreCase))?.Id;
                    if (screen is null)
                        return Results.BadRequest(new { error = "No screen has that name." });
                }

                var now = time.GetUtcNow();
                DateTimeOffset? ends = request.Timer is { } timer ? now.AddSeconds(timer) : null;
                var notice = new Notice(Guid.NewGuid(), request.Title.Trim(), request.Message,
                    request.Level ?? "info",
                    // A finished timer stays long enough to be noticed.
                    ends?.AddSeconds(request.Seconds ?? 60) ?? now.AddSeconds(request.Seconds ?? 60),
                    ends, request.Camera, screen);
                hub.Post(notice);
                return Results.Ok(new { notice.Id });
            })
            .AllowAnonymous();

        api.MapDelete("/notices/{id:guid}", async (Guid id, HttpContext context, ScreenHub hub,
                CancellationToken cancellationToken) =>
            {
                if (!await MayAsync(context, AuthSetup.InteractPolicy, cancellationToken))
                    return Results.Unauthorized();

                hub.Dismiss(id);
                return Results.NoContent();
            })
            .AllowAnonymous();

        api.MapDelete("/notices", async (HttpContext context, ScreenHub hub, CancellationToken cancellationToken) =>
            {
                if (!await MayAsync(context, AuthSetup.AdminPolicy, cancellationToken))
                    return Results.Unauthorized();

                hub.Dismiss();
                return Results.NoContent();
            })
            .AllowAnonymous();

        api.MapGet("/notices/{id:guid}/image", async (Guid id, ScreenHub hub, HomeAssistantService home,
                HttpContext context, CancellationToken cancellationToken) =>
            {
                if (hub.Notices().FirstOrDefault(n => n.Id == id)?.Camera is not { } camera)
                    return Results.NotFound();

                try
                {
                    var (content, type) = await home.CameraAsync(camera, cancellationToken);
                    context.Response.Headers.CacheControl = "no-store";
                    context.Response.Headers.XContentTypeOptions = "nosniff";
                    return Results.Bytes(content, type);
                }
                catch (Exception ex) when (ex is PluginConfigurationException or HttpRequestException
                                               or TaskCanceledException)
                {
                    return Results.NotFound();
                }
            })
            .RequireAuthorization(AuthSetup.ScreenPolicy);

        var admin = api.MapGroup("").RequireAuthorization(AuthSetup.AdminPolicy);

        admin.MapGet("/notices", (ScreenHub hub) => hub.Notices());

        admin.MapPost("/screens/command", async (ScreenCommand command, ScreenHub hub,
            IDbContextFactory<HomeLensDbContext> contexts, CancellationToken cancellationToken) =>
        {
            switch (command.Action)
            {
                case "sleep" or "wake":
                    hub.Sleep(command.Screen, command.Action == "sleep");
                    break;
                case "schedule":
                    hub.Show(command.Screen, null);
                    break;
                case "show":
                    await using (var database = await contexts.CreateDbContextAsync(cancellationToken))
                    {
                        var layout = await database.Layouts.AsNoTracking()
                            .FirstOrDefaultAsync(l => l.Id == command.Page, cancellationToken);
                        if (layout is null)
                            return Results.BadRequest(new { error = "No such page." });

                        hub.Show(command.Screen, LayoutEndpoints.Describe(layout));
                    }

                    break;
                default:
                    return Results.BadRequest(new { error = "Unknown action." });
            }

            return Results.NoContent();
        });

        admin.MapGet("/event-key", async (PluginSettingsService settings, CancellationToken cancellationToken) =>
            new { set = await settings.GetHiddenAsync(Owner, KeyName, cancellationToken) is not null });

        // Shown once; only its hash is kept.
        admin.MapPost("/event-key", async (PluginSettingsService settings, CancellationToken cancellationToken) =>
        {
            var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            await settings.SetHiddenAsync(Owner, KeyName, Hash(key), cancellationToken);
            return new { key };
        });

        admin.MapDelete("/event-key", async (PluginSettingsService settings, CancellationToken cancellationToken) =>
        {
            await settings.SetHiddenAsync(Owner, KeyName, null, cancellationToken);
            return Results.NoContent();
        });
    }

    private static string? Check(NoticeRequest request) =>
        request.Title?.Trim() is not { Length: > 0 and <= 120 } ? "Give a title of up to 120 characters."
        : request.Message?.Length > 1000 ? "The message is too long."
        : request.Level is not (null or "info" or "alert") ? "The level is info or alert."
        : request.Seconds is < 5 or > Day || request.Timer is < 1 or > Day ? "Give a time between 5 seconds and a day."
        : request.Camera is { } camera && !camera.StartsWith("camera.", StringComparison.Ordinal)
            ? "The camera is a camera entity."
        : null;

    private static async Task<bool> MayAsync(HttpContext context, string policy, CancellationToken cancellationToken)
    {
        var settings = context.RequestServices.GetRequiredService<PluginSettingsService>();
        if (context.Request.Headers[KeyHeader].ToString() is { Length: > 0 } key)
        {
            var stored = await settings.GetHiddenAsync(Owner, KeyName, cancellationToken);
            return stored is not null &&
                CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), Encoding.ASCII.GetBytes(Hash(key)));
        }

        var provider = context.RequestServices.GetRequiredService<IAuthorizationPolicyProvider>();
        var evaluator = context.RequestServices.GetRequiredService<Microsoft.AspNetCore.Authorization.Policy.IPolicyEvaluator>();
        var required = (await provider.GetPolicyAsync(policy))!;
        var authentication = await evaluator.AuthenticateAsync(required, context);
        return (await evaluator.AuthorizeAsync(required, authentication, context, null)).Succeeded;
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static async IAsyncEnumerable<SseItem<ScreenState?>> Events(
        ScreenHub hub, DeviceStore devices, Guid? device, CancellationToken stopping,
        [EnumeratorCancellation] CancellationToken aborted)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, aborted);
        await foreach (var state in hub.WatchAsync(device, KeepAlive, linked.Token))
        {
            if (device is { } id && await devices.FindAsync(id, linked.Token) is null)
                yield break;

            yield return new SseItem<ScreenState?>(state, state is null ? "ping" : "state");
        }
    }
}
