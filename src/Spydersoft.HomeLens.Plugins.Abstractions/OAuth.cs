namespace Spydersoft.HomeLens.Plugins;

/// <summary>A plugin that acts for someone's account. The host asks for consent and keeps the tokens.</summary>
public interface IPluginOAuth
{
    /// <summary>What to ask for, or null while the settings it needs are missing.</summary>
    OAuthRequest? Authorization(PluginContext context);
}

/// <param name="Parameters">Extra parameters for the authorization address.</param>
public sealed record OAuthRequest(
    Uri AuthorizationEndpoint,
    Uri TokenEndpoint,
    string ClientId,
    string ClientSecret,
    IReadOnlyList<string> Scopes,
    IReadOnlyDictionary<string, string>? Parameters = null);
