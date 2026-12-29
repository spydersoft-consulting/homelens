using System.Net.Http.Headers;
using System.Text;

namespace Spydersoft.HomeLens.Plugins;

/// <summary>A kind of connection: a service and the credential for it.</summary>
/// <param name="Id">What <see cref="ConnectionAttribute"/> names, such as <c>synology</c>.</param>
/// <param name="Name">What the administrator sees.</param>
/// <param name="Settings">
/// A class of text properties, described like plugin settings. Mark addresses <c>[DataType(DataType.Url)]</c>.
/// </param>
public sealed record ConnectionType(string Id, string Name, Type Settings)
{
    /// <summary>Tries the connection out, throwing when it does not work.</summary>
    public Func<PluginConnection, HttpClient, CancellationToken, Task>? Test { get; init; }

    /// <summary>
    /// For a type that signs in to an account. Its settings then need <c>ClientId</c> and a secret
    /// <c>ClientSecret</c>, and the host asks for consent and keeps the tokens.
    /// </summary>
    public OAuthProvider? OAuth { get; init; }
}

/// <param name="AuthorizationEndpoint">Where the administrator gives consent.</param>
/// <param name="TokenEndpoint">Where codes and refresh tokens are exchanged.</param>
/// <param name="Parameters">Extra parameters for the authorization address.</param>
public sealed record OAuthProvider(
    Uri AuthorizationEndpoint, Uri TokenEndpoint, IReadOnlyDictionary<string, string>? Parameters = null);

/// <summary>Marks a text setting that holds one of the shared connections of a type.</summary>
/// <param name="type">The type a new connection is, unless another is chosen.</param>
/// <param name="others">Further types the setting accepts; the plugin tells them apart by the connection's type.</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ConnectionAttribute(string type, params string[] others) : Attribute
{
    public string Type { get; } = type;

    public IReadOnlyList<string> Types { get; } = [type, .. others];

    /// <summary>For a type that signs in to an account: what this plugin needs to be allowed to do.</summary>
    public string[] Scopes { get; set; } = [];
}

/// <summary>A connection chosen in a plugin's settings, with its secrets.</summary>
public sealed record PluginConnection(string Id, string Type, string Name, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>For a connected account: a current access token.</summary>
    public string? AccessToken { get; init; }

    /// <summary>The type the host provides for Google accounts.</summary>
    public const string Google = "google";

    /// <summary>The type the host provides for HTTP services.</summary>
    public const string WebApi = "web-api";

    /// <summary>The type the host provides for a Grafana server and its service account token.</summary>
    public const string Grafana = "grafana";

    /// <summary>
    /// The type the host provides for signing in to an OpenID Connect server of the administrator's choosing, with a
    /// <c>url</c> for the API and an <c>AccessToken</c> once connected.
    /// </summary>
    public const string OAuth2 = "oauth2";

    /// <summary>A value of the connection, or null when it is not filled in.</summary>
    public string? this[string name] =>
        Values.FirstOrDefault(v => string.Equals(v.Key, name, StringComparison.OrdinalIgnoreCase)).Value is { } value &&
        !string.IsNullOrWhiteSpace(value)
            ? value
            : null;

    /// <summary>A path under the connection's <c>url</c>.</summary>
    public Uri Address(string path = "") =>
        Uri.TryCreate(this["url"]?.TrimEnd('/') + "/" + path, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https"
            ? uri
            : throw new PluginConfigurationException($"the connection '{Name}' needs an http or https address");

    /// <summary>Signs a request the way a <see cref="WebApi"/> connection says to.</summary>
    public void Authorize(HttpRequestMessage request)
    {
        if (this["token"]?.Trim().Split(' ', 2) is { } token)
        {
            request.Headers.Authorization = token.Length == 2
                ? new AuthenticationHeaderValue(token[0], token[1])
                : new AuthenticationHeaderValue("Bearer", token[0]);
        }
        else if (this["account"] is { } account)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{account}:{this["password"]}")));
        }

        if (this["tenant"] is { } tenant)
            request.Headers.Add("X-Scope-OrgID", tenant);
        if (this["headerName"] is { } header && this["headerValue"] is { } value)
            request.Headers.TryAddWithoutValidation(header, value);
    }
}
