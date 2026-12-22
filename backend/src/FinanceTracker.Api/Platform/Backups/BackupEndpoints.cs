using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api.Platform.Backups;

/// <summary>On is false when backups are turned off; the time and size are the newest backup's, if there is one</summary>
public sealed record BackupStatusResponse(bool On, DateTimeOffset? CreatedAt, long? SizeBytes);

public static class BackupEndpoints
{
    public static void MapBackupEndpoints(this IEndpointRouteBuilder app)
    {
        var backups = app.MapGroup("/api/backups").WithTags("Backups");
        backups.MapGet("/newest", Newest).WithName("NewestBackup");
        backups.MapPost("", BackUpNow).WithName("BackUpNow");
    }

    private static Ok<BackupStatusResponse> Newest(DatabaseBackups backups) => TypedResults.Ok(Status(backups));

    /// <summary>Waits for a daily backup already running, then makes another</summary>
    private static async Task<Results<Ok<BackupStatusResponse>, ValidationProblem>> BackUpNow(
        DatabaseBackups backups, CancellationToken cancellationToken)
    {
        if (!backups.Options.Enabled)
            return Refused("Backups are off on this PC.");
        try
        {
            await backups.CreateAsync(BackupReason.Manual, cancellationToken);
        }
        catch (BackupException ex)
        {
            return Refused(ex.Message);
        }
        return TypedResults.Ok(Status(backups));
    }

    private static BackupStatusResponse Status(DatabaseBackups backups) =>
        backups.Options.Enabled && backups.Newest() is { } newest
            ? new(true, newest.CreatedAt, backups.SizeOf(newest))
            : new(backups.Options.Enabled, null, null);

    private static ValidationProblem Refused(string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["backup"] = [message] });
}
