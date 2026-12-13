using System.Text.Json;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>Actions, details and files of the plugins that offer them.</summary>
public static class InteractionEndpoints
{
    public static void MapInteraction(this IEndpointRouteBuilder api, IReadOnlyList<LoadedPlugin> plugins)
    {
        var group = api.MapGroup("/plugins/{id}");

        group.MapPost("/actions/{action}", async (string id, string action, JsonElement arguments,
                PluginRuntime runtime, PluginScheduler scheduler, CancellationToken cancellationToken) =>
            {
                if (Find(plugins, id) is not { Instance: IPluginActions actions } plugin)
                    return Results.NotFound();

                return await RunAsync(async () =>
                {
                    await runtime.CallAsync(plugin, async (context, token) =>
                    {
                        await actions.ActAsync(context, action, arguments, token);
                        return true;
                    }, cancellationToken);
                    scheduler.Refresh(id);
                    return Results.NoContent();
                });
            })
            .RequireAuthorization(AuthSetup.InteractPolicy);

        group.MapGet("/details/{key}", async (string id, string key, PluginRuntime runtime,
                CancellationToken cancellationToken) =>
            {
                if (Find(plugins, id) is not { Instance: IPluginDetails details } plugin)
                    return Results.NotFound();

                return await RunAsync(async () =>
                {
                    var detail = await runtime.CallAsync(plugin,
                        (context, token) => details.DetailAsync(context, key, token), cancellationToken);
                    return detail is null ? Results.NotFound() : Results.Json(detail, JsonSerializerOptions.Web);
                });
            })
            .RequireAuthorization(AuthSetup.InteractPolicy);

        group.MapGet("/files/{key}", async (string id, string key, PluginRuntime runtime, HttpContext http,
                CancellationToken cancellationToken) =>
            {
                if (Find(plugins, id) is not { Instance: IPluginFiles files } plugin)
                    return Results.NotFound();

                return await RunAsync(async () =>
                {
                    var file = await runtime.CallAsync(plugin,
                        (context, token) => files.FileAsync(context, key, token), cancellationToken);
                    if (file is null)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "private, max-age=86400";
                    http.Response.Headers.XContentTypeOptions = "nosniff";
                    return Results.Bytes(file.Content, file.ContentType);
                });
            })
            .RequireAuthorization(AuthSetup.ScreenPolicy);
    }

    private static LoadedPlugin? Find(IReadOnlyList<LoadedPlugin> plugins, string id) =>
        plugins.FirstOrDefault(p => p.Id == id && p.Instance is not null);

    private static async Task<IResult> RunAsync(Func<Task<IResult>> call)
    {
        try
        {
            return await call();
        }
        catch (PluginConfigurationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException or OperationCanceledException)
        {
            return Results.Json(new { error = "The service did not answer." }, statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
