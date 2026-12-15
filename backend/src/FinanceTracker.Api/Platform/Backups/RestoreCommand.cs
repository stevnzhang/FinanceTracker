namespace FinanceTracker.Api.Platform.Backups;

/// <summary>The restore-backup command: lists backups, or restores the named one</summary>
public static class RestoreCommand
{
    public const string CommandName = "restore-backup";

    public static async Task<int> RunAsync(IServiceProvider services, string[] arguments)
    {
        var backups = services.GetRequiredService<DatabaseBackups>();
        try
        {
            if (arguments.Length == 0)
            {
                var files = backups.List();
                Console.WriteLine(files.Count == 0 ? "There are no backups yet." : "Backups, newest first (times in UTC):");
                foreach (var file in files)
                    Console.WriteLine($"  {file.Name}");
                Console.WriteLine($"Restore one with: {CommandName} <file name>");
                return 0;
            }

            var name = Path.GetFileName(arguments[0]);
            Console.WriteLine($"This replaces ALL current data with the backup {name}.");
            Console.WriteLine("The current data is backed up first, so you can undo this by restoring that backup.");
            Console.Write("Type yes to continue: ");
            if (Console.ReadLine()?.Trim() != "yes")
            {
                Console.WriteLine("Nothing changed.");
                return 1;
            }

            var safetyBackup = await backups.RestoreAsync(name);
            Console.WriteLine($"Restored {name}. The data from before is saved as {safetyBackup}.");
            Console.WriteLine("Now restart the app: docker compose restart app");
            Console.WriteLine("Sign in with the password that was set when the backup was made.");
            return 0;
        }
        catch (BackupException error)
        {
            Console.Error.WriteLine(error.Message);
            Console.Error.WriteLine("Your current data was not changed.");
            return 1;
        }
    }
}
