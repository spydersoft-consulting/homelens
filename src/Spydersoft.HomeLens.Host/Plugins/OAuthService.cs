using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using OpenTelemetry;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <param name="Scopes">Asked for at consent; a refresh keeps what was granted.</param>
public sealed record OAuthRequest(
    Uri AuthorizationEndpoint,
    Uri TokenEndpoint,
    string ClientId,
    string ClientSecret,
    IReadOnlyList<string> Scopes,
    IReadOnlyDictionary<string, string>? Parameters = null);

/// <summary>The authorization code flow with PKCE, for connections. Only the refresh token is stored.</summary>
public sealed class OAuthService(PluginSettingsService settings, HttpClient http, TimeProvider time)
{
    private const string RefreshToken = "$refreshToken";
    private static readonly TimeSpan ConsentTime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, Consent> _pending = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, AccessToken> _tokens = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _refreshing = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Discovered> _discovered = new(StringComparer.Ordinal);

    private sealed record Discovered(Uri Authorization, Uri Token, DateTimeOffset Expires);

    private sealed record Metadata(
        [property: JsonPropertyName("issuer")] string? Issuer,
        [property: JsonPropertyName("authorization_endpoint")] string? AuthorizationEndpoint,
        [property: JsonPropertyName("token_endpoint")] string? TokenEndpoint);

    private sealed record Consent(string Owner, string Verifier, string RedirectUri, OAuthRequest Request, DateTimeOffset Expires);

    private sealed record AccessToken(string Value, DateTimeOffset Expires);

    private sealed record TokenReply(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("error")] string? Error);

    public async Task<bool> ConnectedAsync(string owner, CancellationToken cancellationToken) =>
        await settings.GetHiddenAsync(owner, RefreshToken, cancellationToken) is not null;

    /// <summary>The address to send the administrator to.</summary>
    public string Begin(string owner, OAuthRequest request, string redirectUri)
    {
        foreach (var (key, consent) in _pending)
        {
            if (consent.Expires < time.GetUtcNow())
                _pending.TryRemove(key, out _);
        }

        var state = Random();
        var verifier = Random();
        _pending[state] = new Consent(owner, verifier, redirectUri, request, time.GetUtcNow() + ConsentTime);

        var parameters = new Dictionary<string, string?>(request.Parameters?.ToDictionary(p => p.Key, p => (string?)p.Value) ?? [])
        {
            ["response_type"] = "code",
            ["client_id"] = request.ClientId,
            ["redirect_uri"] = redirectUri,
            ["scope"] = string.Join(' ', request.Scopes),
            ["state"] = state,
            ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256"
        };
        return QueryHelpers.AddQueryString(request.AuthorizationEndpoint.ToString(), parameters);
    }

    /// <returns>The owner that is now connected, or null when the consent is unknown, expired or refused.</returns>
    public async Task<string?> CompleteAsync(string state, string code, CancellationToken cancellationToken)
    {
        if (!_pending.TryRemove(state, out var consent) || consent.Expires < time.GetUtcNow())
            return null;

        var reply = await TokenAsync(consent.Request, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = consent.RedirectUri,
            ["code_verifier"] = consent.Verifier
        }, cancellationToken);
        if (reply.RefreshToken is null)
            return null;

        _tokens.TryRemove(consent.Owner, out _);
        await settings.SetHiddenAsync(consent.Owner, RefreshToken, reply.RefreshToken, cancellationToken);
        return consent.Owner;
    }

    public async Task DisconnectAsync(string owner, CancellationToken cancellationToken)
    {
        _tokens.TryRemove(owner, out _);
        await settings.SetHiddenAsync(owner, RefreshToken, null, cancellationToken);
    }

    /// <summary>A current access token, or null when the owner is not connected.</summary>
    public async Task<string?> AccessTokenAsync(string owner, OAuthRequest request, CancellationToken cancellationToken)
    {
        // A refresh token that is replaced on use must not be used twice at once.
        var gate = _refreshing.GetOrAdd(owner, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await CurrentTokenAsync(owner, request, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>The sign-in addresses an OpenID Connect server publishes about itself.</summary>
    public async Task<(Uri Authorization, Uri Token)> DiscoverAsync(string authority, CancellationToken cancellationToken)
    {
        var issuer = authority.TrimEnd('/');
        if (_discovered.TryGetValue(issuer, out var known) && known.Expires > time.GetUtcNow())
            return (known.Authorization, known.Token);

        var address = Secure(issuer + "/.well-known/openid-configuration");
        Metadata? metadata;
        try
        {
            metadata = JsonSerializer.Deserialize<Metadata>(await http.GetStringAsync(address, cancellationToken));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new PluginConfigurationException("the sign-in server did not describe itself");
        }

        if (metadata?.Issuer?.TrimEnd('/') != issuer)
            throw new PluginConfigurationException("the sign-in server calls itself something other than its address");

        var found = new Discovered(Secure(metadata.AuthorizationEndpoint), Secure(metadata.TokenEndpoint),
            time.GetUtcNow() + TimeSpan.FromHours(1));
        _discovered[issuer] = found;
        return (found.Authorization, found.Token);
    }

    // Codes, secrets and tokens travel to these, so plain http stays on this machine.
    private static Uri Secure(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            ? uri
            : throw new PluginConfigurationException("the sign-in server needs https addresses");

    private async Task<string?> CurrentTokenAsync(string owner, OAuthRequest request, CancellationToken cancellationToken)
    {
        if (await settings.GetHiddenAsync(owner, RefreshToken, cancellationToken) is not { } refresh)
            return null;
        if (_tokens.TryGetValue(owner, out var token) && token.Expires > time.GetUtcNow())
            return token.Value;

        var reply = await TokenAsync(request,
            new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refresh }, cancellationToken);
        if (reply.AccessToken is null)
        {
            throw new PluginConfigurationException(reply.Error == "invalid_grant"
                ? "the consent has expired or was withdrawn; connect the account again"
                : "the account did not give access");
        }

        if (reply.RefreshToken is { } replaced && replaced != refresh)
            await settings.SetHiddenAsync(owner, RefreshToken, replaced, cancellationToken);
        _tokens[owner] = new AccessToken(reply.AccessToken,
            time.GetUtcNow() + TimeSpan.FromSeconds(Math.Max(reply.ExpiresIn - 60, 0)));
        return reply.AccessToken;
    }

    private async Task<TokenReply> TokenAsync(
        OAuthRequest request, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        form["client_id"] = request.ClientId;
        form["client_secret"] = request.ClientSecret;
        using (SuppressInstrumentationScope.Begin())
        {
            using var response = await http.PostAsync(request.TokenEndpoint, new FormUrlEncodedContent(form), cancellationToken);
            try
            {
                return JsonSerializer.Deserialize<TokenReply>(await response.Content.ReadAsStringAsync(cancellationToken))
                    ?? new TokenReply(null, null, 0, null);
            }
            catch (JsonException)
            {
                return new TokenReply(null, null, 0, null);
            }
        }
    }

    private static string Random() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
}
