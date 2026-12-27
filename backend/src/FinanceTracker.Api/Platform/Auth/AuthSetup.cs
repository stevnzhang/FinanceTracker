using System.Security.Claims;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Platform.Auth;

public static class AuthSetup
{
    /// <summary>Cookie sign-in (HttpOnly, Secure, SameSite=Strict); every endpoint needs it unless AllowAnonymous</summary>
    public static void AddOwnerSignIn(this WebApplicationBuilder builder)
    {
        // Cookie keys must survive restarts or every restart signs you out
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName("FinanceTracker");
        var keysPath = builder.Configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrEmpty(keysPath))
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        builder.Services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "ft_session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.ExpireTimeSpan = SignInRules.KeepSignedIn;
                options.SlidingExpiration = true;

                // The API answers 401/403 and the frontend shows the sign-in screen
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
                options.Events.OnValidatePrincipal = RejectOldSessions;
            });

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());
    }

    /// <summary>Signs everyone in when the test copy is told to skip the password; never in the everyday app or once real banks are connected</summary>
    public static void UseSkippedPassword(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() || app.Configuration["Auth:SkipPassword"] != "true" || app.Configuration["Plaid:Environment"] == "production")
            return;
        app.Use((http, next) =>
        {
            if (http.User.Identity?.IsAuthenticated != true)
                http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "owner")], "SkippedPassword"));
            return next(http);
        });
    }

    /// <summary>Rejects cookies from before a sign-out-everywhere or password reset</summary>
    private static async Task RejectOldSessions(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var current = await db.Owner.Select(o => (int?)o.SessionVersion).SingleOrDefaultAsync();
        var inCookie = context.Principal?.FindFirst(SignInRules.SessionVersionClaim)?.Value;

        if (current is null || inCookie != current.Value.ToString())
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
