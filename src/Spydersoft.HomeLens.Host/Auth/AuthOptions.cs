namespace Spydersoft.HomeLens.Host.Auth;

/// <summary>The "Admin" configuration section.</summary>
public sealed class AuthOptions
{
    public const string Section = "Admin";

    /// <summary>Every request counts as an administrator and a screen. For local development only.</summary>
    public bool AllowAnonymous { get; set; }

    /// <summary>A local administrator password, for installs without an identity provider.</summary>
    public string? Password { get; set; }

    public OidcOptions Oidc { get; set; } = new();
}

public sealed class OidcOptions
{
    public string? Authority { get; set; }
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }

    /// <summary>Space separated, added to "openid profile".</summary>
    public string? Scopes { get; set; }

    /// <summary>The claim, and the value of it, that make someone an administrator.</summary>
    public string AdminClaim { get; set; } = "role";

    public string AdminValue { get; set; } = "homelens.admin";

    public bool Enabled => !string.IsNullOrEmpty(Authority) && !string.IsNullOrEmpty(ClientId);
}
