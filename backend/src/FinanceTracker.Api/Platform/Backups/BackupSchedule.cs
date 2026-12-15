namespace FinanceTracker.Api.Platform.Backups;

/// <summary>A backup is due when there's none since the latest 1:00 PM, which also catches up missed days</summary>
public static class BackupSchedule
{
    /// <summary>The most recent daily backup time at or before <paramref name="now"/></summary>
    public static DateTimeOffset LatestSlot(DateTimeOffset now, TimeOnly dailyAt, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var day = DateOnly.FromDateTime(local);
        if (TimeOnly.FromDateTime(local) < dailyAt)
            day = day.AddDays(-1);

        var slot = day.ToDateTime(dailyAt);
        return new DateTimeOffset(slot, zone.GetUtcOffset(slot));
    }

    public static bool IsDue(DateTimeOffset? newestBackup, DateTimeOffset now, TimeOnly dailyAt, TimeZoneInfo zone) =>
        newestBackup is null || newestBackup < LatestSlot(now, dailyAt, zone);
}
