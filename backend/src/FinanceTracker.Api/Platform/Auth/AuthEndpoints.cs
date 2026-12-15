using System.Security.Claims;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Platform.Auth;

public sealed record SignInRequest(string Password, bool KeepSignedIn);

/// <summary>Why sign-in failed: wrong-password, paused or no-password</summary>
public sealed record SignInProblem(string Code, int? TriesLeft = null, int? RetryAfterSeconds = null);

/// <summary>TimeZone is the configured zone as an IANA name, which decides "today" for new entries</summary>
public sealed record SessionResponse(bool SignedIn, bool PasswordSet, string TimeZone);

public static class AuthEndpoints
{
    // One sign-in at a time so parallel guesses can't beat the wrong-password limit
    private static readonly SemaphoreSlim OneAttemptAtATime = new(1, 1);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        auth.MapPost("/sign-in", SignIn).AllowAnonymous().WithName("SignIn")
            .Produces<SignInProblem>(StatusCodes.Status401Unauthorized)
            .Produces<SignInProblem>(StatusCodes.Status409Conflict)
            .Produces<SignInProblem>(StatusCodes.Status429TooManyRequests);
        auth.MapGet("/session", GetSession).AllowAnonymous().WithName("GetSession");
        auth.MapPost("/sign-out", (Delegate)SignOut).AllowAnonymous().WithName("SignOut");
        auth.MapPost("/sign-out-everywhere", SignOutEverywhere).WithName("SignOutEverywhere");
    }

    private static async Task<IResult> SignIn(SignInRequest request, HttpContext http, AppDbContext db, TimeProvider clock, ILogger<SignInRequest> log)
    {
        await OneAttemptAtATime.WaitAsync(http.RequestAborted);
        try
        {
            var owner = await db.Owner.SingleOrDefaultAsync(http.RequestAborted);
            if (owner?.PasswordHash is null)
                return Problem(StatusCodes.Status409Conflict, new SignInProblem("no-password"));

            var now = clock.GetUtcNow();
            if (owner.LockedUntil > now)
                return Paused(owner.LockedUntil.Value - now);

            var hasher = new PasswordHasher<Owner>();
            var result = hasher.VerifyHashedPassword(owner, owner.PasswordHash, request.Password ?? "");

            if (result == PasswordVerificationResult.Failed)
            {
                owner.FailedSignIns++;
                if (owner.FailedSignIns >= SignInRules.MaxWrongPasswords)
                {
                    owner.FailedSignIns = 0;
                    owner.LockedUntil = now + SignInRules.PauseAfterTooManyTries;
                    await db.SaveChangesAsync(http.RequestAborted);
                    log.LogWarning("Sign-in paused after {Count} wrong passwords", SignInRules.MaxWrongPasswords);
                    return Paused(SignInRules.PauseAfterTooManyTries);
                }
                await db.SaveChangesAsync(http.RequestAborted);
                log.LogInformation("Wrong password ({Count} of {Max})", owner.FailedSignIns, SignInRules.MaxWrongPasswords);
                return Problem(StatusCodes.Status401Unauthorized,
                    new SignInProblem("wrong-password", TriesLeft: SignInRules.MaxWrongPasswords - owner.FailedSignIns));
            }

            if (result == PasswordVerificationResult.SuccessRehashNeeded)
                owner.PasswordHash = hasher.HashPassword(owner, request.Password!);
            owner.FailedSignIns = 0;
            owner.LockedUntil = null;
            await db.SaveChangesAsync(http.RequestAborted);

            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Name, "owner"),
                    new Claim(SignInRules.SessionVersionClaim, owner.SessionVersion.ToString()),
                ],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await http.SignInAsync(new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = request.KeepSignedIn });
            return TypedResults.NoContent();
        }
        finally
        {
            OneAttemptAtATime.Release();
        }
    }

    private static async Task<Ok<SessionResponse>> GetSession(HttpContext http, AppDbContext db, TimeProvider clock) =>
        TypedResults.Ok(new SessionResponse(
            SignedIn: http.User.Identity?.IsAuthenticated == true,
            PasswordSet: await db.Owner.AnyAsync(o => o.PasswordHash != null),
            TimeZone: IanaName(clock.LocalTimeZone)));

    // Windows names its zones differently (e.g. "Eastern Standard Time") when run outside Docker
    private static string IanaName(TimeZoneInfo zone) =>
        zone.HasIanaId ? zone.Id
        : TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana
        : "UTC";

    private static async Task<NoContent> SignOut(HttpContext http)
    {
        await http.SignOutAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Signs out every device by raising the session version</summary>
    private static async Task<NoContent> SignOutEverywhere(HttpContext http, AppDbContext db, TimeProvider clock)
    {
        var owner = await db.Owner.SingleAsync();
        owner.SessionVersion++;
        owner.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync();
        await http.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static IResult Paused(TimeSpan left) =>
        Problem(StatusCodes.Status429TooManyRequests,
            new SignInProblem("paused", RetryAfterSeconds: (int)Math.Ceiling(left.TotalSeconds)));

    private static IResult Problem(int status, SignInProblem problem) => TypedResults.Json(problem, statusCode: status);
}
