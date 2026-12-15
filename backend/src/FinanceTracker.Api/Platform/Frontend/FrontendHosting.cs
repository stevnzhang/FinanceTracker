using Microsoft.Net.Http.Headers;

namespace FinanceTracker.Api.Platform.Frontend;

/// <summary>Serves the built React app from wwwroot so pages and API share one address; no sign-in needed</summary>
public static class FrontendHosting
{
    private static readonly StaticFileOptions Options = new()
    {
        OnPrepareResponse = context =>
        {
            // Hashed asset names can be cached forever; index.html must always be re-checked
            context.Context.Response.Headers[HeaderNames.CacheControl] =
                context.File.Name == "index.html" || !context.Context.Request.Path.StartsWithSegments("/assets")
                    ? "no-cache"
                    : "public, max-age=31536000, immutable";
        },
    };

    public static void UseFrontendFiles(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(Options);
    }

    /// <summary>Any other non-API address opens the app, which picks the screen</summary>
    public static void MapFrontend(this WebApplication app)
    {
        app.Map("/api/{**rest}", () => Results.NotFound()).AllowAnonymous().ExcludeFromDescription();
        app.MapFallbackToFile("index.html", Options).AllowAnonymous();
    }
}
