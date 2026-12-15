using FinanceTracker.Api.Platform.Backups;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Platform.Database;

public static class DatabaseMigration
{
    /// <summary>Backs up, then applies pending migrations at startup; if the backup fails the app doesn't start</summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var backups = scope.ServiceProvider.GetRequiredService<DatabaseBackups>();

        // A new empty database has nothing to lose
        if (backups.Options.Enabled
            && (await db.Database.GetPendingMigrationsAsync()).Any()
            && (await db.Database.GetAppliedMigrationsAsync()).Any())
        {
            await backups.CreateAsync(BackupReason.BeforeMigration);
        }

        await db.Database.MigrateAsync();
    }
}
