using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public static class OAuthEndpoints
{
    private const string CallbackPath = "/api/v1/oauth/callback";

    public static void MapOAuth(this IEndpointRouteBuilder api, IReadOnlyList<LoadedPlugin> plugins)
    {
        var group = api.MapGroup("").RequireAuthorization(AuthSetup.AdminPolicy);

        group.MapGet("/plugins/{id}/oauth", async (string id, HttpContext http, PluginRuntime runtime,
            OAuthService oauth, CancellationToken cancellationToken) =>
        {
            if (Find(plugins, id) is not { Instance: IPluginOAuth provider } plugin)
                return Results.Ok(new { supported = false });

            return Results.Ok(new
            {
                supported = true,
                ready = await RequestAsync(runtime, plugin, provider, cancellationToken) is not null,
                connected = await oauth.ConnectedAsync(id, cancellationToken),
                redirectUri = RedirectUri(http)
            });
        });

        group.MapPost("/plugins/{id}/oauth", async (string id, HttpContext http, PluginRuntime runtime,
            OAuthService oauth, CancellationToken cancellationToken) =>
        {
            if (Find(plugins, id) is not { Instance: IPluginOAuth provider } plugin)
                return Results.NotFound();

            return await RequestAsync(runtime, plugin, provider, cancellationToken) is { } request
                ? Results.Ok(new { url = oauth.Begin(id, request, RedirectUri(http)) })
                : Results.BadRequest(new { error = "Save the client ID and secret first." });
        });

        group.MapDelete("/plugins/{id}/oauth", async (string id, OAuthService oauth, PluginScheduler scheduler,
            CancellationToken cancellationToken) =>
        {
            await oauth.DisconnectAsync(id, cancellationToken);
            scheduler.Refresh(id);
            return Results.NoContent();
        });

        // Where the account provider sends the administrator's browser back to.
        group.MapGet("/oauth/callback", async (string? state, string? code, OAuthService oauth,
            PluginScheduler scheduler, CancellationToken cancellationToken) =>
        {
            var plugin = state is null || code is null
                ? null
                : await oauth.CompleteAsync(state, code, cancellationToken);
            if (plugin is not null)
                scheduler.Refresh(plugin);
            return Results.Redirect(plugin is null ? "/admin/plugins?connect=failed" : "/admin/plugins");
        });
    }

    private static LoadedPlugin? Find(IReadOnlyList<LoadedPlugin> plugins, string id) =>
        plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null);

    private static string RedirectUri(HttpContext http) =>
        $"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}{CallbackPath}";

    private static async Task<OAuthRequest?> RequestAsync(PluginRuntime runtime, LoadedPlugin plugin,
        IPluginOAuth provider, CancellationToken cancellationToken)
    {
        try
        {
            return await runtime.SettingsContextAsync(plugin, provider.Authorization, cancellationToken);
        }
        catch (PluginConfigurationException)
        {
            return null;
        }
    }
}
