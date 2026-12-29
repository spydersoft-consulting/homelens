using Microsoft.AspNetCore.Http.Features;
using Spydersoft.HomeLens.Host.Auth;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public static class PackageEndpoints
{
    private const string ZipType = "application/zip";

    public static void MapPackages(this IEndpointRouteBuilder api)
    {
        var packages = api.MapGroup("/plugins/packages").RequireAuthorization(AuthSetup.AdminPolicy);

        packages.MapGet("", (PluginPackages store, IConfiguration configuration) =>
            new { uploadAllowed = UploadAllowed(configuration), packages = store.List() });

        // The content type makes a browser ask before another site can send one, and this app never says yes.
        packages.MapPost("", async (HttpContext context, PluginPackages store, IConfiguration configuration) =>
        {
            if (!UploadAllowed(configuration))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            if (!string.Equals(context.Request.ContentType, ZipType, StringComparison.OrdinalIgnoreCase))
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = PluginPackages.MaxUpload + 1;

            var (id, error) = await store.AddAsync(context.Request.Body, context.RequestAborted);
            return error is null ? Results.Ok(new { id }) : Results.BadRequest(new { error });
        });

        packages.MapDelete("/{id}", async (string id, PluginPackages store, CancellationToken cancellationToken) =>
            await store.RemoveAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound());

        packages.MapGet("/available", async (string feed, PluginFeeds feeds, CancellationToken cancellationToken) =>
        {
            var (found, error) = await feeds.TryAsync(() => feeds.SearchAsync(feed, cancellationToken));
            return new { plugins = found ?? [], error };
        });

        packages.MapGet("/versions",
            async (string feed, string package, PluginFeeds feeds, CancellationToken cancellationToken) =>
            {
                var (found, error) = await feeds.TryAsync(() => feeds.VersionsAsync(feed, package, cancellationToken));
                return new { versions = found ?? [], error };
            });

        // Only a JSON body binds, which another site cannot send without asking first.
        packages.MapPost("/install",
            async (Install install, PluginPackages store, PluginFeeds feeds, IConfiguration configuration,
                CancellationToken cancellationToken) =>
            {
                if (!UploadAllowed(configuration))
                    return Results.StatusCode(StatusCodes.Status403Forbidden);

                var (result, error) = await feeds.TryAsync(async () =>
                {
                    await using var content =
                        await feeds.DownloadAsync(install.Feed, install.Package, install.Version, cancellationToken);
                    var added = await store.AddAsync(content, cancellationToken, install.Feed, install.Package);
                    return added.Error is null ? added.Id! : throw new PluginConfigurationException(added.Error);
                });
                return error is null ? Results.Ok(new { id = result }) : Results.BadRequest(new { error });
            });

        // Whatever runs the app is expected to start it again.
        api.MapPost("/restart", (HttpContext context, IHostApplicationLifetime lifetime) =>
            {
                if (!context.Request.HasJsonContentType())
                    return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

                context.Response.OnCompleted(() =>
                {
                    lifetime.StopApplication();
                    return Task.CompletedTask;
                });
                return Results.Accepted();
            })
            .RequireAuthorization(AuthSetup.AdminPolicy);
    }

    private sealed record Install(string Feed, string Package, string Version);

    private static bool UploadAllowed(IConfiguration configuration) =>
        configuration.GetValue("Plugins:AllowUpload", true);
}
