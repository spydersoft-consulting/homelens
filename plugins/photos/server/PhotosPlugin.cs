using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Plugin.Photos;

/// <summary>Sign-in to a Synology NAS.</summary>
public sealed class SynologyConnection
{
    public const string Type = "synology";

    [DataType(DataType.Url)]
    [Display(Name = "NAS address", Description = "Such as https://nas.example.com:5001.")]
    public string? Url { get; set; }

    public string? Account { get; set; }

    [Secret]
    public string? Password { get; set; }
}

public sealed class PhotosSettings
{
    [Connection(SynologyConnection.Type)]
    [Display(GroupName = "Photos", Name = "Synology connection")]
    public string? Connection { get; set; }

    [Display(GroupName = "Photos", Description = "Photos with any of these tags.")]
    public List<string> Tags { get; set; } = [];

    [Display(GroupName = "Photos", Description = "Photos in any of these albums.")]
    public List<string> Albums { get; set; } = [];

    [Display(GroupName = "Photos", Name = "Shared space", Description = "Look for tags in the shared space too.")]
    public bool SharedSpace { get; set; }

    [Display(GroupName = "Display", Name = "Seconds per photo")]
    public int Seconds { get; set; } = 60;

    [Display(GroupName = "Photos", Name = "Photos in rotation")]
    public int MaxPhotos { get; set; } = 200;

    [Display(GroupName = "Display", Name = "Fit", Description = "contain shows the whole photo; cover fills the frame.")]
    [AllowedValues("contain", "cover")]
    public string Fit { get; set; } = "contain";

    [Display(GroupName = "Display", Name = "Show the date", Description = "The month each photo was taken, under it.")]
    public bool ShowDate { get; set; }

    [AllowedValues("thin", "wide", "none")]
    [Display(GroupName = "Display")]
    public string Frame { get; set; } = "thin";
}

public sealed record PhotosData(IReadOnlyList<Photo> Photos, int Seconds, string Fit, bool ShowDate, string Frame);

/// <param name="Key">What the screen asks the host for.</param>
public sealed record Photo(string Key, DateTimeOffset? TakenAt);

/// <summary>Photographs from Synology Photos, chosen by tag or album.</summary>
public sealed class PhotosPlugin : IHomeLensPlugin, IPluginFiles
{
    private const int PageSize = 1000;
    private const int MaxItems = 5000;

    // Only what the last fetch chose is served, so a screen cannot browse the library.
    private volatile Dictionary<string, Thumbnail> _chosen = [];
    private volatile Session? _session;

    public Type SettingsType => typeof(PhotosSettings);

    public IReadOnlyList<ConnectionType> ConnectionTypes =>
    [
        new(SynologyConnection.Type, "Synology", typeof(SynologyConnection))
        {
            Test = async (nas, http, cancellationToken) => await SignInAsync(http, Check(nas), cancellationToken)
        }
    ];

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(30);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<PhotosSettings>();
        var nas = Nas(context, settings);
        if (settings.Tags.Count == 0 && settings.Albums.Count == 0)
            throw new PluginConfigurationException("name a tag or an album");

        _session = null;
        var found = new Dictionary<string, (Thumbnail Thumbnail, DateTimeOffset? TakenAt)>(StringComparer.Ordinal);

        async Task AddItems(int space, Dictionary<string, string> filter)
        {
            filter["additional"] = """["thumbnail"]""";
            foreach (var item in await ListAsync<Item>(context, nas, Api(space, "Browse.Item"), filter, cancellationToken))
            {
                var thumbnail = item.Additional?.Thumbnail;
                if (thumbnail?.CacheKey is null)
                    continue;

                var unit = thumbnail.UnitId ?? item.Id;
                found[$"{space}-{unit}"] = (new Thumbnail(space, unit, thumbnail.CacheKey),
                    item.Time > 0 ? DateTimeOffset.FromUnixTimeSeconds(item.Time) : null);
            }
        }

        var wanted = settings.Tags.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var space = 0; wanted.Count > 0 && space <= (settings.SharedSpace ? 1 : 0); space++)
        {
            var tags = await ListAsync<Named>(context, nas, Api(space, "Browse.GeneralTag"), [], cancellationToken);
            foreach (var tag in tags.Where(t => wanted.Contains(t.Name ?? "")))
                await AddItems(space, new() { ["general_tag_id"] = $"{tag.Id}" });
        }

        if (settings.Albums.Count > 0)
        {
            var names = settings.Albums.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var albums = await ListAsync<Named>(context, nas, "SYNO.Foto.Browse.Album", [], cancellationToken);
            foreach (var album in albums.Where(a => names.Contains(a.Name ?? "")))
                await AddItems(0, new() { ["album_id"] = $"{album.Id}" });
        }

        if (found.Count == 0)
            throw new PluginConfigurationException("no photos have those tags or are in those albums");

        var all = found.ToArray();
        Random.Shared.Shuffle(all);
        var chosen = all.Take(Math.Clamp(settings.MaxPhotos, 1, 1000)).ToList();
        _chosen = chosen.ToDictionary(p => p.Key, p => p.Value.Thumbnail);

        return new PhotosData([.. chosen.Select(p => new Photo(p.Key, p.Value.TakenAt))],
            Math.Max(settings.Seconds, 5), settings.Fit, settings.ShowDate, settings.Frame);
    }

    public async Task<PluginFile?> FileAsync(PluginContext context, string key, CancellationToken cancellationToken)
    {
        var nas = Nas(context, context.SettingsAs<PhotosSettings>());
        if (!_chosen.TryGetValue(key, out var thumbnail))
            return null;

        for (var attempt = 0; ; attempt++)
        {
            var parameters = new Dictionary<string, string>
            {
                ["api"] = Api(thumbnail.Space, "Thumbnail"),
                ["version"] = "2",
                ["method"] = "get",
                ["id"] = $"{thumbnail.Unit}",
                ["cache_key"] = $"\"{thumbnail.CacheKey}\"",
                ["type"] = "\"unit\"",
                ["size"] = "\"xl\""
            };
            using var response = await SendAsync(context, nas, parameters, cancellationToken);
            var type = response.Content.Headers.ContentType?.MediaType;
            if (type?.StartsWith("image/", StringComparison.Ordinal) == true)
                return new PluginFile(await response.Content.ReadAsByteArrayAsync(cancellationToken), type);

            // Anything else is an error, most often an expired session.
            _session = null;
            if (attempt > 0)
                return null;
        }
    }

    private static string Api(int space, string name) => space == 1 ? $"SYNO.FotoTeam.{name}" : $"SYNO.Foto.{name}";

    private static PluginConnection Nas(PluginContext context, PhotosSettings settings) =>
        Check(context.Connection(settings.Connection)
              ?? throw new PluginConfigurationException("choose a Synology connection"));

    private static PluginConnection Check(PluginConnection nas)
    {
        if (nas["url"] is null)
            throw new PluginConfigurationException("set the NAS address");
        if (nas["account"] is null || nas["password"] is null)
            throw new PluginConfigurationException("set the NAS account and password");
        return nas;
    }

    private async Task<List<T>> ListAsync<T>(PluginContext context, PluginConnection nas, string api,
        Dictionary<string, string> filter, CancellationToken cancellationToken)
    {
        var all = new List<T>();
        while (all.Count < MaxItems)
        {
            var parameters = new Dictionary<string, string>(filter)
            {
                ["api"] = api,
                ["version"] = "1",
                ["method"] = "list",
                ["offset"] = $"{all.Count}",
                ["limit"] = $"{PageSize}"
            };
            using var response = await SendAsync(context, nas, parameters, cancellationToken);
            var reply = await response.Content.ReadFromJsonAsync<Reply<Listing<T>>>(cancellationToken);
            if (reply is not { Success: true, Data.List: { } page })
                throw new PluginConfigurationException($"the NAS refused {api} (error {reply?.Error?.Code})");

            all.AddRange(page);
            if (page.Count < PageSize)
                break;
        }

        return all;
    }

    private async Task<HttpResponseMessage> SendAsync(PluginContext context, PluginConnection nas,
        Dictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        var session = _session ??= await SignInAsync(context.Http, nas, cancellationToken);
        parameters["_sid"] = session.Sid!;

        // A form, so that neither the session nor anything else ends up in an address.
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint(nas))
        {
            Content = new FormUrlEncodedContent(parameters)
        };
        // DSM looks for the session in its cookie, and for the token when it guards against forged requests.
        request.Headers.Add("Cookie", $"id={session.Sid}");
        if (session.Token is { } token)
            request.Headers.Add("X-SYNO-TOKEN", token);
        var response = await context.Http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return response;
    }

    private static async Task<Session> SignInAsync(
        HttpClient http, PluginConnection nas, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsync(Endpoint(nas),
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["api"] = "SYNO.API.Auth",
                ["version"] = "6",
                ["method"] = "login",
                ["enable_syno_token"] = "yes",
                ["account"] = nas["account"]!,
                ["passwd"] = nas["password"]!,
                ["format"] = "sid"
            }), cancellationToken);
        response.EnsureSuccessStatusCode();

        var reply = await response.Content.ReadFromJsonAsync<Reply<Session>>(cancellationToken);
        return reply is { Success: true, Data.Sid: not null }
            ? reply.Data
            : throw new PluginConfigurationException($"the NAS refused the sign-in (error {reply?.Error?.Code})");
    }

    private static Uri Endpoint(PluginConnection nas) => nas.Address("webapi/entry.cgi");

    private sealed record Thumbnail(int Space, long Unit, string CacheKey);

    private sealed record Reply<T>(bool Success, T? Data, Failure? Error);

    private sealed record Failure(int Code);

    private sealed record Session(string? Sid, [property: JsonPropertyName("synotoken")] string? Token);

    private sealed record Listing<T>(List<T>? List);

    private sealed record Named(long Id, string? Name);

    private sealed record Item(long Id, long Time, Extra? Additional);

    private sealed record Extra(ThumbnailInfo? Thumbnail);

    private sealed record ThumbnailInfo(
        [property: JsonPropertyName("cache_key")] string? CacheKey,
        [property: JsonPropertyName("unit_id")] long? UnitId);
}
