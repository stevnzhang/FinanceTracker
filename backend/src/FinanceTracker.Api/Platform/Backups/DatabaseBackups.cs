using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Npgsql;

namespace FinanceTracker.Api.Platform.Backups;

/// <summary>Makes, lists, prunes and restores encrypted pg_dump backups; logs only file names</summary>
public sealed partial class DatabaseBackups(
    string connectionString, BackupOptions options, TimeProvider clock, ILogger<DatabaseBackups> logger)
{
    public BackupOptions Options => options;

    // One backup at a time, so the daily job and Back up now never write the same file
    private const int AlwaysKept = 10;
    private readonly SemaphoreSlim _creating = new(1, 1);

    private string Folder => options.Enabled
        ? options.Folder!
        : throw new BackupException("Backups are off: Backups:Folder is not set.");

    /// <summary>Backs up the database now and returns the file name</summary>
    public async Task<string> CreateAsync(string reason, CancellationToken cancellationToken = default)
    {
        await _creating.WaitAsync(cancellationToken);
        try
        {
            return await CreateNowAsync(reason, cancellationToken);
        }
        finally
        {
            _creating.Release();
        }
    }

    private async Task<string> CreateNowAsync(string reason, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Folder);
        var dump = await RunToolAsync("pg_dump", ["--format=custom"], input: null, database: null, cancellationToken);
        var file = BackupFile.Create(clock.GetUtcNow(), reason);
        var path = Path.Combine(Folder, file.Name);

        // Temporary name first so a half-written file never looks like a backup
        await File.WriteAllBytesAsync(path + ".partial", BackupEncryption.Encrypt(dump, options.Passphrase!), cancellationToken);
        File.Move(path + ".partial", path);
        logger.LogInformation("Backup saved: {FileName}", file.Name);

        // Only after a success, so failing backups can't delete every old one, and never before a restore, which may need an old one
        if (reason != BackupReason.BeforeRestore)
            DeleteExpired();
        return file.Name;
    }

    /// <summary>The backups in the folder, newest first</summary>
    public IReadOnlyList<BackupFile> List() => !Directory.Exists(Folder)
        ? []
        : Directory.EnumerateFiles(Folder, "*" + BackupFile.Extension)
            .Select(path => BackupFile.TryParse(Path.GetFileName(path)))
            .OfType<BackupFile>()
            .OrderByDescending(file => file.CreatedAt)
            .ToList();

    public BackupFile? Newest() => List().FirstOrDefault();

    /// <summary>The backup file's size in bytes</summary>
    public long SizeOf(BackupFile file) => new FileInfo(Path.Combine(Folder, file.Name)).Length;

    /// <summary>
    /// Replaces the database with a backup and returns the name of the safety backup made first
    /// Restores into a side database and swaps it in only on success, so a failure changes nothing
    /// </summary>
    public async Task<string> RestoreAsync(string fileName, CancellationToken cancellationToken = default)
    {
        var file = BackupFile.TryParse(fileName)
            ?? throw new BackupException($"\"{fileName}\" is not a backup file name.");
        var path = Path.Combine(Folder, file.Name);
        if (!File.Exists(path))
            throw new BackupException($"There is no backup named {file.Name} in the backups folder.");
        var dump = BackupEncryption.Decrypt(await File.ReadAllBytesAsync(path, cancellationToken), options.Passphrase!);

        var safetyBackup = await CreateAsync(BackupReason.BeforeRestore, cancellationToken);

        var database = new NpgsqlConnectionStringBuilder(connectionString).Database!;
        var staging = database + "_restore";
        var replaced = database + "_replaced";
        await RunAdminSqlAsync($"DROP DATABASE IF EXISTS {Quote(staging)} WITH (FORCE)", cancellationToken);
        await RunAdminSqlAsync($"CREATE DATABASE {Quote(staging)}", cancellationToken);
        try
        {
            await RunToolAsync("pg_restore", ["--no-owner", "--no-acl", "--exit-on-error", "--single-transaction"],
                dump, staging, cancellationToken);
        }
        catch
        {
            await RunAdminSqlAsync($"DROP DATABASE IF EXISTS {Quote(staging)} WITH (FORCE)", cancellationToken);
            throw;
        }

        NpgsqlConnection.ClearAllPools();
        await RunAdminSqlAsync($"DROP DATABASE IF EXISTS {Quote(replaced)} WITH (FORCE)", cancellationToken);
        // Both renames happen or neither, so a crash never leaves the app without a database
        await RunAdminSqlAsync($"""
            BEGIN;
            SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{database.Replace("'", "''")}';
            ALTER DATABASE {Quote(database)} RENAME TO {Quote(replaced)};
            ALTER DATABASE {Quote(staging)} RENAME TO {Quote(database)};
            COMMIT;
            """, cancellationToken);
        await RunAdminSqlAsync($"DROP DATABASE {Quote(replaced)} WITH (FORCE)", cancellationToken);
        logger.LogInformation("Backup restored: {FileName}", file.Name);
        return safetyBackup;
    }

    private void DeleteExpired()
    {
        var now = clock.GetUtcNow();
        // The newest stay whatever their age: on a new PC every backup copied to it may be old
        foreach (var file in List().Skip(AlwaysKept).Where(file => file.CreatedAt < now.AddDays(-options.KeepDays)))
        {
            File.Delete(Path.Combine(Folder, file.Name));
            logger.LogInformation("Old backup deleted: {FileName}", file.Name);
        }
    }

    /// <summary>Runs pg_dump or pg_restore and returns its output</summary>
    private async Task<byte[]> RunToolAsync(
        string tool, string[] arguments, byte[]? input, string? database, CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        var start = new ProcessStartInfo(ToolPath(tool))
        {
            RedirectStandardInput = input is not null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in (string[])[
            "--host", connection.Host!, "--port", connection.Port.ToString(CultureInfo.InvariantCulture),
            "--username", connection.Username!, "--dbname", database ?? connection.Database!, "--no-password",
            .. arguments])
        {
            start.ArgumentList.Add(argument);
        }
        // Password via the environment, never the command line
        start.Environment["PGPASSWORD"] = connection.Password ?? "";
        if (connection.GssEncryptionMode == GssEncryptionMode.Disable)
            start.Environment["PGGSSENCMODE"] = "disable";

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception)
        {
            throw new BackupException(
                $"{tool} was not found. Install the PostgreSQL 18 command-line tools (see README.md) or set Backups:ToolsFolder.");
        }

        using (process)
        {
            var output = new MemoryStream();
            var reading = process.StandardOutput.BaseStream.CopyToAsync(output, cancellationToken);
            var errors = process.StandardError.ReadToEndAsync(cancellationToken);
            if (input is not null)
            {
                await process.StandardInput.BaseStream.WriteAsync(input, cancellationToken);
                process.StandardInput.Close();
            }
            await Task.WhenAll(reading, errors);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
                throw new BackupException($"{tool} failed (exit code {process.ExitCode}): {(await errors).Trim()}");
            return output.ToArray();
        }
    }

    private string ToolPath(string tool) => string.IsNullOrWhiteSpace(options.ToolsFolder)
        ? tool
        : Path.Combine(options.ToolsFolder, OperatingSystem.IsWindows() ? tool + ".exe" : tool);

    /// <summary>Runs database-level SQL from the postgres maintenance database</summary>
    private async Task RunAdminSqlAsync(string sql, CancellationToken cancellationToken)
    {
        var admin = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false };
        await using var connection = new NpgsqlConnection(admin.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}

public static class BackupReason
{
    public const string Daily = "daily";
    public const string BeforeMigration = "before-migration";
    public const string BeforeRestore = "before-restore";
    public const string Manual = "manual";
}

/// <summary>A backup file such as financetracker-20261214-180000Z-daily.backup (UTC)</summary>
public sealed partial record BackupFile(string Name, DateTimeOffset CreatedAt, string Reason)
{
    public const string Extension = ".backup";
    private const string TimeFormat = "yyyyMMdd-HHmmss";

    public static BackupFile Create(DateTimeOffset createdAt, string reason)
    {
        var name = $"financetracker-{createdAt.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}Z-{reason}{Extension}";
        return TryParse(name)!;
    }

    public static BackupFile? TryParse(string name)
    {
        var match = NamePattern().Match(name);
        if (!match.Success)
            return null;

        var createdAt = DateTimeOffset.ParseExact(match.Groups[1].Value, TimeFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal);
        return new BackupFile(name, createdAt, match.Groups[2].Value);
    }

    [GeneratedRegex(@"^financetracker-(\d{8}-\d{6})Z-([a-z-]+)\.backup$")]
    private static partial Regex NamePattern();
}

/// <summary>A backup problem with a message for the person running the app</summary>
public sealed class BackupException(string message) : Exception(message);
