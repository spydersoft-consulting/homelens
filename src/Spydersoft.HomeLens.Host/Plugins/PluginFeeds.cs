using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

public sealed record FeedPlugin(string PackageId, string Version, string? Title, string? Description, string? By);

/// <summary>Finds and fetches plugins on the NuGet (v3) feeds that have been added as connections.</summary>
public sealed partial class PluginFeeds(ConnectionService connections, HttpClient http)
{
    public const string Tag = "homelens-plugin";

    private const int PageSize = 100;
    private const int MostListed = 1000;

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_.-]{0,99}\z")]
    private static partial Regex PackageIdPattern();

    [GeneratedRegex(@"^[0-9][A-Za-z0-9.+-]{0,63}\z")]
    private static partial Regex VersionPattern();

    public static async Task TestAsync(PluginConnection feed, HttpClient http, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(feed, http, Index(feed), cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Gives the result, or why there is none in words for an administrator.</summary>
    public async Task<(T? Result, string? Error)> TryAsync<T>(Func<Task<T>> work) where T : class
    {
        try
        {
            return (await work(), null);
        }
        catch (PluginConfigurationException ex)
        {
            return (null, ex.Message);
        }
        catch (HttpRequestException ex)
        {
            return (null, ex.StatusCode is { } status ? $"The feed answered {(int)status}." : "The feed did not answer.");
        }
        catch (Exception ex) when (ex is JsonException or TaskCanceledException or UriFormatException
                                       or InvalidOperationException or KeyNotFoundException)
        {
            return (null, "That did not answer like a NuGet feed.");
        }
    }

    public async Task<IReadOnlyList<FeedPlugin>> SearchAsync(string feedId, CancellationToken cancellationToken)
    {
        var feed = await FeedAsync(feedId, cancellationToken);
        var search = await ResourceAsync(feed, "SearchQueryService", cancellationToken);
        var found = (await PageAsync(feed, search, Tag, 0, cancellationToken))
            .GetProperty("data").EnumerateArray().ToList();
        // GitHub Packages matches no search term against tags, so there everything has to be listed.
        if (found.Count == 0)
        {
            found = await AllAsync(feed, search, cancellationToken);
        }

        return
        [
            .. found
                .Where(p => Words(p, "tags").SelectMany(t => t.Split(' '))
                    .Contains(Tag, StringComparer.OrdinalIgnoreCase))
                .Select(p => new FeedPlugin(
                    p.GetProperty("id").GetString()!,
                    p.GetProperty("version").GetString()!,
                    Words(p, "title").FirstOrDefault(),
                    Words(p, "description").FirstOrDefault(),
                    // Owners are who may publish it; authors are whatever the package says.
                    string.Join(", ", Words(p, "owners") is { Count: > 0 } owners ? owners : Words(p, "authors"))))
        ];
    }

    private Task<JsonElement> PageAsync(
        PluginConnection feed, string search, string terms, int skip, CancellationToken cancellationToken) =>
        JsonAsync(feed,
            new Uri($"{search}?q={terms}&prerelease=true&semVerLevel=2.0.0&skip={skip}&take={PageSize}"),
            cancellationToken);

    private async Task<List<JsonElement>> AllAsync(
        PluginConnection feed, string search, CancellationToken cancellationToken)
    {
        var all = new List<JsonElement>();
        var total = 0;
        do
        {
            var page = await PageAsync(feed, search, "", all.Count, cancellationToken);
            var data = page.GetProperty("data").EnumerateArray().ToList();
            if (data.Count == 0)
            {
                break;
            }

            all.AddRange(data);
            total = page.TryGetProperty("totalHits", out var hits) ? hits.GetInt32() : 0;
        }
        // A feed with more than this is a public one, where the tag search is the way in.
        while (all.Count < total && total <= MostListed);

        return all;
    }

    /// <summary>Oldest first, as the feed lists them.</summary>
    public async Task<IReadOnlyList<string>> VersionsAsync(
        string feedId, string package, CancellationToken cancellationToken)
    {
        var id = Checked(package, PackageIdPattern());
        var feed = await FeedAsync(feedId, cancellationToken);
        var content = await ResourceAsync(feed, "PackageBaseAddress/3.0.0", cancellationToken);
        var index = await JsonAsync(feed, new Uri($"{content.TrimEnd('/')}/{id}/index.json"), cancellationToken);
        return [.. index.GetProperty("versions").EnumerateArray().Select(v => v.GetString()!)];
    }

    public async Task<Stream> DownloadAsync(
        string feedId, string package, string version, CancellationToken cancellationToken)
    {
        var id = Checked(package, PackageIdPattern());
        var number = Checked(version, VersionPattern()).Split('+')[0];
        var feed = await FeedAsync(feedId, cancellationToken);
        var content = await ResourceAsync(feed, "PackageBaseAddress/3.0.0", cancellationToken);
        var response = await SendAsync(feed, http,
            new Uri($"{content.TrimEnd('/')}/{id}/{number}/{id}.{number}.nupkg"), cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(cancellationToken);
    }

    // The index is a file, which a trailing slash would turn into a folder.
    private static Uri Index(PluginConnection feed) => new(feed.Address().AbsoluteUri.TrimEnd('/'));

    private static string Checked(string value, Regex pattern) =>
        pattern.IsMatch(value) && !value.Contains("..")
            ? value.ToLowerInvariant()
            : throw new PluginConfigurationException("That is not a package and version.");

    private async Task<PluginConnection> FeedAsync(string id, CancellationToken cancellationToken) =>
        (await connections.ListAsync(cancellationToken))
        .FirstOrDefault(c => c.Id == id && c.Type == ConnectionService.NuGetFeed)
        ?? throw new PluginConfigurationException("That feed is gone.");

    private async Task<string> ResourceAsync(PluginConnection feed, string type, CancellationToken cancellationToken)
    {
        var index = await JsonAsync(feed, Index(feed), cancellationToken);
        return index.GetProperty("resources").EnumerateArray()
            .FirstOrDefault(r => r.GetProperty("@type").GetString() is { } named &&
                                 (named == type || named.StartsWith(type + "/", StringComparison.Ordinal)))
            is { ValueKind: JsonValueKind.Object } resource
            ? resource.GetProperty("@id").GetString()!
            : throw new PluginConfigurationException($"The feed offers no {type.Split('/')[0]}.");
    }

    private async Task<JsonElement> JsonAsync(PluginConnection feed, Uri address, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(feed, http, address, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    private static Task<HttpResponseMessage> SendAsync(
        PluginConnection feed, HttpClient http, Uri address, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd("HomeLens");
        // A feed names the addresses of its own services; its token goes only to the host it was saved with.
        var home = feed.Address();
        if (feed["token"] is { } token && address.Host == home.Host && address.Port == home.Port &&
            (address.Scheme == Uri.UriSchemeHttps || address.Scheme == home.Scheme))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{feed["account"] ?? "homelens"}:{token}")));
        }

        return http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    private static IReadOnlyList<string> Words(JsonElement package, string name) =>
        !package.TryGetProperty(name, out var value) ? []
        : value.ValueKind == JsonValueKind.String ? [value.GetString()!]
        : value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray().Select(v => v.ToString())]
        : [];
}
