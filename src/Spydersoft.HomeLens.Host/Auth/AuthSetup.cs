using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.RateLimiting;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Secrets;

namespace Spydersoft.HomeLens.Host.Auth;

public static class AuthSetup
{
    public const string AdminScheme = "Admin";
    public const string AdminPolicy = "Admin";
    public const string ScreenPolicy = "Screen";
    public const string InteractPolicy = "Interact";
    public const string AdminRole = "homelens:admin";
    public const string PasswordLimit = "password";
    public const string PairingLimit = "pairing";

    public static void AddHomeLensAuth(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var section = builder.Configuration.GetSection(AuthOptions.Section);
        var options = section.Get<AuthOptions>() ?? new AuthOptions();
        services.Configure<AuthOptions>(section);

        services.AddDataProtection().SetApplicationName("homelens").PersistKeysToDbContext<HomeLensDbContext>();
        services.AddOptions<KeyManagementOptions>().Configure<SecretProtector>(
            (keys, protector) => keys.XmlEncryptor = new KeyEncryptor(protector));

        services.AddSingleton<DeviceStore>();
        services.AddSingleton<PairingService>();

        var authentication = services.AddAuthentication(AdminScheme)
            .AddCookie(AdminScheme, cookie =>
            {
                cookie.Cookie.Name = "homelens.admin";
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                cookie.ExpireTimeSpan = TimeSpan.FromDays(7);
                cookie.SlidingExpiration = true;
                // An API answers with a status; the shell decides what to show.
                cookie.Events.OnRedirectToLogin = context => Status(context.Response, StatusCodes.Status401Unauthorized);
                cookie.Events.OnRedirectToAccessDenied = context => Status(context.Response, StatusCodes.Status403Forbidden);
            })
            .AddScheme<AuthenticationSchemeOptions, DeviceAuthenticationHandler>(DeviceAuthenticationHandler.SchemeName, null);

        if (options.Oidc.Enabled)
            authentication.AddOpenIdConnect(oidc => Configure(oidc, options.Oidc));

        services.AddAuthorizationBuilder()
            .AddPolicy(AdminPolicy, policy =>
            {
                if (options.AllowAnonymous)
                    policy.RequireAssertion(_ => true);
                else
                    policy.AddAuthenticationSchemes(AdminScheme).RequireRole(AdminRole);
            })
            .AddPolicy(ScreenPolicy, policy =>
            {
                if (options.AllowAnonymous)
                    policy.RequireAssertion(_ => true);
                else
                    policy.AddAuthenticationSchemes(AdminScheme, DeviceAuthenticationHandler.SchemeName)
                        .RequireAuthenticatedUser();
            })
            .AddPolicy(InteractPolicy, policy =>
            {
                if (options.AllowAnonymous)
                    policy.RequireAssertion(_ => true);
                else
                    policy.AddAuthenticationSchemes(AdminScheme, DeviceAuthenticationHandler.SchemeName)
                        .RequireAssertion(context => context.User.IsInRole(AdminRole) ||
                            context.User.HasClaim(c => c.Type == DeviceAuthenticationHandler.InteractClaim));
            });

        // One bucket for everyone: the client address behind a proxy chain is not dependable.
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddFixedWindowLimiter(PasswordLimit, window => Window(window, 10));
            limiter.AddFixedWindowLimiter(PairingLimit, window => Window(window, 30));
        });
    }

    public static ClaimsPrincipal Administrator(string name) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.Role, AdminRole)], AdminScheme));

    private static void Window(FixedWindowRateLimiterOptions window, int permits)
    {
        window.PermitLimit = permits;
        window.Window = TimeSpan.FromMinutes(1);
    }

    private static Task Status(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }

    private static void Configure(OpenIdConnectOptions oidc, OidcOptions settings)
    {
        oidc.SignInScheme = AdminScheme;
        oidc.Authority = settings.Authority;
        oidc.ClientId = settings.ClientId;
        oidc.ClientSecret = settings.ClientSecret;
        oidc.ResponseType = "code";
        oidc.UsePkce = true;
        oidc.MapInboundClaims = false;
        foreach (var scope in (settings.Scopes ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            oidc.Scope.Add(scope);

        // The session is this app's own, holding only that someone is an administrator.
        oidc.Events.OnTicketReceived = context =>
        {
            var principal = context.Principal!;
            if (!principal.HasClaim(settings.AdminClaim, settings.AdminValue))
            {
                context.Response.Redirect("/admin?error=not-admin");
                context.HandleResponse();
                return Task.CompletedTask;
            }

            context.Principal = Administrator(principal.FindFirst("name")?.Value ?? "administrator");
            return Task.CompletedTask;
        };
        oidc.Events.OnRemoteFailure = context =>
        {
            context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("SignIn")
                .LogWarning(context.Failure, "Sign-in failed");
            context.Response.Redirect("/admin?error=sign-in-failed");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }
}
