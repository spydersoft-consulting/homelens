using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;

namespace Spydersoft.HomeLens.Host.Auth;

/// <summary>A paired screen's token, from a bearer header or a cookie (EventSource cannot send headers).</summary>
public sealed class DeviceAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, DeviceStore devices)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Device";
    public const string CookieName = "homelens.device";
    public const string DeviceIdClaim = "homelens:device";
    public const string InteractClaim = "homelens:interact";

    // Browsers cap a cookie's life at 400 days; it is renewed whenever the screen asks for its session.
    private static readonly TimeSpan CookieLifetime = TimeSpan.FromDays(400);

    public static void SetCookie(HttpResponse response, string token) =>
        response.Cookies.Append(CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = response.HttpContext.Request.IsHttps,
            MaxAge = CookieLifetime
        });

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers[HeaderNames.Authorization].ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header["Bearer ".Length..].Trim()
            : Request.Cookies[CookieName];
        if (string.IsNullOrEmpty(token))
            return AuthenticateResult.NoResult();

        if (await devices.FindByTokenAsync(token, Context.RequestAborted) is not { } device)
            return AuthenticateResult.Fail("Unknown device token.");

        var identity = new ClaimsIdentity([new Claim(DeviceIdClaim, device.Id.ToString())], SchemeName);
        if (device.CanInteract)
            identity.AddClaim(new Claim(InteractClaim, "true"));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
