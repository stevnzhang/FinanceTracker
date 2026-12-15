namespace FinanceTracker.Api.Platform.Backups;

/// <summary>Checks every 5 minutes whether a daily backup is due, which also copes with the PC sleeping</summary>
public sealed class BackupJob(DatabaseBackups backups, TimeProvider clock, ILogger<BackupJob> logger) : BackgroundService
{
    public static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!backups.Options.Enabled)
            return;

        using var timer = new PeriodicTimer(CheckEvery, clock);
        do
        {
            try
            {
                // TimeZoneInfo.Local follows TZ in .env
                if (BackupSchedule.IsDue(backups.Newest()?.CreatedAt, clock.GetUtcNow(), backups.Options.DailyAt, TimeZoneInfo.Local))
                    await backups.CreateAsync(BackupReason.Daily, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Backup failed; trying again in {Minutes} minutes", CheckEvery.TotalMinutes);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
