using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api.Platform.Health;

public sealed record HealthResponse(string Status);

public static class HealthEndpoint
{
    /// <summary>GET /api/health: 200 when the database is reachable, 503 otherwise</summary>
    public static void MapHealthEndpoint(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/health", GetHealth).AllowAnonymous().WithName("GetHealth");

    private static async Task<Results<Ok<HealthResponse>, JsonHttpResult<HealthResponse>>> GetHealth(
        AppDbContext db, CancellationToken cancellationToken) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? TypedResults.Ok(new HealthResponse("ok"))
            : TypedResults.Json(new HealthResponse("database unavailable"),
                statusCode: StatusCodes.Status503ServiceUnavailable);
}
