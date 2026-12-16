using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Layouts;

namespace Spydersoft.HomeLens.Host.Auth;

public sealed record DeviceInfo(
    Guid Id, string Name, string? Profile, DateTime CreatedAt, DateTime LastSeenAt, IReadOnlyList<Guid> Pages, bool CanInteract,
    string? NightFrom, string? NightTo, int NightBrightness, string? Theme, int? Scale, string? Background,
    string? BackgroundOffFrom, string? BackgroundOffTo, int? IdleSeconds);

public sealed record SignInMethods(bool Oidc, bool Password);

public sealed record Session(bool Admin, DeviceInfo? Device, SignInMethods SignIn);

public sealed record PasswordRequest(string Password);

public sealed record ClaimRequest(string PollToken);

public sealed record ClaimResult(string Token, DeviceInfo Device);

public sealed record PairRequest(string Code, string Name, string? Profile);

public sealed record DeviceUpdate(
    string Name, string? Profile, IReadOnlyList<Guid>? Pages = null, bool CanInteract = false,
    string? NightFrom = null, string? NightTo = null, int NightBrightness = 0, string? Theme = null,
    int? Scale = null, string? Background = null, string? BackgroundOffFrom = null, string? BackgroundOffTo = null,
    int? IdleSeconds = null);

public static partial class AuthEndpoints
{
    private const int MaxName = 60;
    private const int MaxProfile = 20;

    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        api.MapGet("/session", SessionAsync);

        api.MapGet("/auth/login", (string? returnTo, IOptions<AuthOptions> options) => options.Value.Oidc.Enabled
            ? Results.Challenge(new AuthenticationProperties { RedirectUri = ReturnTo(returnTo) },
                [OpenIdConnectDefaults.AuthenticationScheme])
            : Results.NotFound());

        api.MapPost("/auth/password", PasswordAsync).RequireRateLimiting(AuthSetup.PasswordLimit);

        api.MapPost("/auth/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(AuthSetup.AdminScheme);
            return Results.NoContent();
        });

        api.MapPost("/pairing", (PairingService pairing) =>
                pairing.Start() is { } start
                    ? Results.Ok(start)
                    : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
            .RequireRateLimiting(AuthSetup.PairingLimit);

        api.MapPost("/pairing/claim", ClaimAsync);

        var devices = api.MapGroup("/devices").RequireAuthorization(AuthSetup.AdminPolicy);

        devices.MapGet("", async (DeviceStore store, CancellationToken cancellationToken) =>
            (await store.ListAsync(cancellationToken)).Select(Describe));

        devices.MapPost("/approve", (PairRequest request, PairingService pairing) =>
        {
            if (Check(request.Name, request.Profile) is { } error)
                return Results.BadRequest(new { error });

            return pairing.Approve(request.Code ?? "", new ApprovedPairing(request.Name.Trim(), request.Profile))
                ? Results.NoContent()
                : Results.BadRequest(new { error = "No screen is waiting with that code." });
        });

        devices.MapPut("/{id:guid}", async (Guid id, DeviceUpdate update, DeviceStore store,
            CancellationToken cancellationToken) =>
        {
            var error = Check(update.Name, update.Profile) ??
                (LayoutEndpoints.Hours(update.NightFrom, update.NightTo) && update.NightBrightness is >= 0 and <= 100
                    ? null
                    : "Give both times or neither, and a brightness from 0 to 100.") ??
                (update.Theme is null or "dark" or "black" or "light" or "midnight" or "forest" or "autumn" or "festive"
                    or "frost" or "paper" ? null : "Unknown theme.") ??
                (update.Background?.Split(',').All(b =>
                    b is "snow" or "lights" or "stars" or "fireflies" or "leaves" or "confetti") is false
                    ? "Unknown background."
                    : null) ??
                (LayoutEndpoints.Hours(update.BackgroundOffFrom, update.BackgroundOffTo)
                    ? null
                    : "Give both background times or neither.") ??
                (update.IdleSeconds is null or 0 or (>= 10 and <= 3600) ? null : "Give an idle time from 10 seconds to an hour, or 0 for never.") ??
                (update.Scale is null or (>= 50 and <= 200) ? null : "Give a size from 50 to 200.");
            if (error is not null)
                return Results.BadRequest(new { error });

            return await store.UpdateAsync(id, update with { Name = update.Name.Trim() }, cancellationToken)
                ? Results.NoContent()
                : Results.NotFound();
        });

        devices.MapDelete("/{id:guid}", async (Guid id, DeviceStore store, CancellationToken cancellationToken) =>
            await store.RemoveAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound());
    }

    private static string ReturnTo(string? returnTo) =>
        returnTo is "/control" || (returnTo is not null && PairingReturn().IsMatch(returnTo)) ? returnTo : "/admin";

    [GeneratedRegex("^/admin/screens\\?code=[A-Z0-9]{4,12}$")]
    private static partial Regex PairingReturn();

    private static string? Check(string? name, string? profile)
    {
        if (name?.Trim() is not { Length: > 0 and <= MaxName })
            return $"Give the screen a name of up to {MaxName} characters.";

        return profile is { Length: > MaxProfile } ? "Unknown display profile." : null;
    }

    private static DeviceInfo Describe(Device device) =>
        new(device.Id, device.Name, device.Profile, device.CreatedAt, device.LastSeenAt, LayoutEndpoints.DevicePages(device),
            device.CanInteract, device.NightFrom, device.NightTo, device.NightBrightness, device.Theme, device.Scale,
            device.Background, device.BackgroundOffFrom, device.BackgroundOffTo, device.IdleSeconds);

    private static async Task<IResult> SessionAsync(
        HttpContext context, IOptions<AuthOptions> options, DeviceStore store, CancellationToken cancellationToken)
    {
        var admin = options.Value.AllowAnonymous ||
                    (await context.AuthenticateAsync(AuthSetup.AdminScheme)).Principal?.IsInRole(AuthSetup.AdminRole) == true;

        DeviceInfo? device = null;
        var result = await context.AuthenticateAsync(DeviceAuthenticationHandler.SchemeName);
        if (Guid.TryParse(result.Principal?.FindFirst(DeviceAuthenticationHandler.DeviceIdClaim)?.Value, out var id) &&
            await store.FindAsync(id, cancellationToken) is { } found)
        {
            device = Describe(found);
            if (context.Request.Cookies[DeviceAuthenticationHandler.CookieName] is { } cookie)
                DeviceAuthenticationHandler.SetCookie(context.Response, cookie);
        }

        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new Session(admin, device,
            new SignInMethods(options.Value.Oidc.Enabled, !string.IsNullOrEmpty(options.Value.Password))));
    }

    private static async Task<IResult> PasswordAsync(
        PasswordRequest request, HttpContext context, IOptions<AuthOptions> options)
    {
        if (options.Value.Password is not { Length: > 0 } password)
            return Results.NotFound();

        if (!CryptographicOperations.FixedTimeEquals(Hash(request.Password ?? ""), Hash(password)))
            return Results.Unauthorized();

        await context.SignInAsync(AuthSetup.AdminScheme, AuthSetup.Administrator("administrator"));
        return Results.NoContent();

        static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }

    private static async Task<IResult> ClaimAsync(ClaimRequest request, HttpContext context, PairingService pairing,
        DeviceStore store, CancellationToken cancellationToken)
    {
        var (known, approval) = pairing.Collect(request.PollToken ?? "");
        if (!known)
            return Results.NotFound();
        if (approval is null)
            return Results.Accepted();

        var (device, token) = await store.AddAsync(approval.Name, approval.Profile, cancellationToken);
        DeviceAuthenticationHandler.SetCookie(context.Response, token);
        // In the body too, for a client that sends it as a bearer header.
        return Results.Ok(new ClaimResult(token, Describe(device)));
    }
}
