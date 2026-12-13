using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using OpenTelemetry;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <summary>The authorization code flow with PKCE, on behalf of plugins. Only the refresh token is stored.</summary>
public sealed class OAuthService(PluginSettingsService settings, HttpClient http, TimeProvider time)
{
    private const string RefreshToken = "$refreshToken";
    private static readonly TimeSpan ConsentTime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, Consent> _pending = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, AccessToken> _tokens = new(StringComparer.Ordinal);

    private sealed record Consent(string Plugin, string Verifier, string RedirectUri, OAuthRequest Request, DateTimeOffset Expires);

    private sealed record AccessToken(string Value, DateTimeOffset Expires);

    private sealed record TokenReply(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("error")] string? Error);

    public async Task<bool> ConnectedAsync(string plugin, CancellationToken cancellationToken) =>
        await settings.GetHiddenAsync(plugin, RefreshToken, cancellationToken) is not null;

    /// <summary>The address to send the administrator to.</summary>
    public string Begin(string plugin, OAuthRequest request, string redirectUri)
    {
        foreach (var (key, consent) in _pending)
        {
            if (consent.Expires < time.GetUtcNow())
                _pending.TryRemove(key, out _);
        }

        var state = Random();
        var verifier = Random();
        _pending[state] = new Consent(plugin, verifier, redirectUri, request, time.GetUtcNow() + ConsentTime);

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

    /// <returns>The plugin that is now connected, or null when the consent is unknown, expired or refused.</returns>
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

        _tokens.TryRemove(consent.Plugin, out _);
        await settings.SetHiddenAsync(consent.Plugin, RefreshToken, reply.RefreshToken, cancellationToken);
        return consent.Plugin;
    }

    public async Task DisconnectAsync(string plugin, CancellationToken cancellationToken)
    {
        _tokens.TryRemove(plugin, out _);
        await settings.SetHiddenAsync(plugin, RefreshToken, null, cancellationToken);
    }

    /// <summary>A current access token, or null when the plugin is not connected.</summary>
    public async Task<string?> AccessTokenAsync(string plugin, OAuthRequest request, CancellationToken cancellationToken)
    {
        if (await settings.GetHiddenAsync(plugin, RefreshToken, cancellationToken) is not { } refresh)
            return null;
        if (_tokens.TryGetValue(plugin, out var token) && token.Expires > time.GetUtcNow())
            return token.Value;

        var reply = await TokenAsync(request,
            new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refresh }, cancellationToken);
        if (reply.AccessToken is null)
        {
            throw new PluginConfigurationException(reply.Error == "invalid_grant"
                ? "the consent has expired or was withdrawn; connect the account again"
                : "the account did not give access");
        }

        _tokens[plugin] = new AccessToken(reply.AccessToken,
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
