namespace FinanceTracker.Api.Platform.Backups;

/// <summary>Backup settings, set in compose.yaml for Docker</summary>
public sealed class BackupOptions
{
    /// <summary>Where backups are written; empty turns backups off</summary>
    public string? Folder { get; set; }

    /// <summary>Encrypts every backup (BACKUP_PASSPHRASE in .env)</summary>
    public string? Passphrase { get; set; }

    /// <summary>Folder with pg_dump and pg_restore; empty means PATH</summary>
    public string? ToolsFolder { get; set; }

    /// <summary>Daily backup time in the PC's time zone (TZ in .env)</summary>
    public TimeOnly DailyAt { get; set; } = new(13, 0);

    /// <summary>Backups older than this are deleted after a new one succeeds</summary>
    public int KeepDays { get; set; } = 30;

    public bool Enabled => !string.IsNullOrWhiteSpace(Folder);
}

public static class BackupSetup
{
    /// <summary>Encrypted daily backups with a backup before every migration</summary>
    public static void AddBackups(this WebApplicationBuilder builder)
    {
        // Read lazily so the integration tests can override settings
        builder.Services.AddSingleton(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var options = configuration.GetSection("Backups").Get<BackupOptions>() ?? new BackupOptions();
            if (options.Enabled && string.IsNullOrWhiteSpace(options.Passphrase))
                throw new InvalidOperationException(
                    "Backups:Passphrase is missing (BACKUP_PASSPHRASE in .env). Backups are never written unencrypted.");

            return new DatabaseBackups(
                configuration.GetConnectionString("Default")!,
                options,
                services.GetRequiredService<TimeProvider>(),
                services.GetRequiredService<ILogger<DatabaseBackups>>());
        });
        builder.Services.AddHostedService<BackupJob>();
    }
}
