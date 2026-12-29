using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Platform.Auth;
using FinanceTracker.Api.Platform.Backups;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using FinanceTracker.Tests.Ledger;

namespace FinanceTracker.Tests.Platform;

/// <summary>Backup encryption, no database needed</summary>
public class BackupEncryptionTests
{
    private static readonly byte[] Dump = "pretend this is a pg_dump"u8.ToArray();

    [Fact]
    public void Encrypted_backup_opens_with_the_same_passphrase() =>
        Assert.Equal(Dump, BackupEncryption.Decrypt(BackupEncryption.Encrypt(Dump, "right passphrase"), "right passphrase"));

    [Fact]
    public void Encrypted_backup_does_not_contain_the_data()
    {
        var encrypted = BackupEncryption.Encrypt(Dump, "right passphrase");

        Assert.Equal(-1, encrypted.AsSpan().IndexOf(Dump));
    }

    [Fact]
    public void Wrong_passphrase_is_refused()
    {
        var encrypted = BackupEncryption.Encrypt(Dump, "right passphrase");

        Assert.Throws<BackupException>(() => BackupEncryption.Decrypt(encrypted, "wrong passphrase"));
    }

    [Fact]
    public void A_changed_file_is_refused()
    {
        var encrypted = BackupEncryption.Encrypt(Dump, "right passphrase");
        encrypted[^1] ^= 1;

        Assert.Throws<BackupException>(() => BackupEncryption.Decrypt(encrypted, "right passphrase"));
    }

    [Fact]
    public void A_file_that_is_not_a_backup_is_refused() =>
        Assert.Throws<BackupException>(() => BackupEncryption.Decrypt("not a backup at all, just text"u8.ToArray(), "x"));
}

/// <summary>The daily backup is due when there's no backup since the latest 1:00 PM</summary>
public class BackupScheduleTests
{
    private static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeOnly OnePm = new(13, 0);

    // Times are Eastern (-05:00 in December); 2026-12-11 is a Friday
    [Theory]
    [InlineData(null, "2026-12-12T09:00-05:00", true)]                       // never backed up
    [InlineData("2026-12-11T13:00-05:00", "2026-12-12T12:59-05:00", false)] // before today's 1:00 PM
    [InlineData("2026-12-11T13:00-05:00", "2026-12-12T13:00-05:00", true)]  // today's 1:00 PM
    [InlineData("2026-12-12T13:00-05:00", "2026-12-12T13:05-05:00", false)] // already done today
    [InlineData("2026-12-11T13:05-05:00", "2026-12-13T09:00-05:00", true)]  // PC was off Saturday: catch up Sunday morning
    [InlineData("2026-12-12T13:01-05:00", "2026-12-13T09:00-05:00", false)] // Saturday's was made
    [InlineData("2026-12-12T23:30-05:00", "2026-12-13T09:00-05:00", false)] // any backup since the slot counts
    public void Due_when_there_is_no_backup_since_the_latest_1pm(string? newest, string now, bool due) =>
        Assert.Equal(due, BackupSchedule.IsDue(
            newest is null ? null : DateTimeOffset.Parse(newest), DateTimeOffset.Parse(now), OnePm, Eastern));

    [Fact]
    public void One_pm_follows_daylight_saving_time()
    {
        // In July New York is -04:00, so 1:00 PM is 17:00 UTC
        var slot = BackupSchedule.LatestSlot(DateTimeOffset.Parse("2026-07-01T20:00Z"), OnePm, Eastern);

        Assert.Equal(DateTimeOffset.Parse("2026-07-01T17:00Z"), slot);
    }
}

/// <summary>Real backups with pg_dump and pg_restore, which must be installed on this PC; the tests are in two classes so they run in parallel</summary>
public abstract class BackupTestBase(ApiFixture fixture) : IClassFixture<ApiFixture>, IDisposable
{
    protected ApiFixture Fixture { get; } = fixture;

    protected const string Passphrase = "test passphrase";
    protected readonly string _folder = Directory.CreateTempSubdirectory("financetracker-backups-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // Being cut off by the restore is expected, so it just connects again
    protected static async Task KeepConnectingAsync(string database, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var connection = new Npgsql.NpgsqlConnection(database);
                await connection.OpenAsync(CancellationToken.None);
                await using var command = new Npgsql.NpgsqlCommand("SELECT 1", connection);
                await command.ExecuteScalarAsync(CancellationToken.None);
            }
            catch (Npgsql.NpgsqlException)
            {
                await Task.Delay(5, CancellationToken.None);
            }
        }
    }

    protected DatabaseBackups Backups(string database, TimeProvider? clock = null, string passphrase = Passphrase) =>
        new(database,
            new BackupOptions { Folder = _folder, Passphrase = passphrase, ToolsFolder = PostgresTools.Folder },
            clock ?? TimeProvider.System,
            NullLogger<DatabaseBackups>.Instance);

    protected async Task StartAppAsync(string database)
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Default", database)
            .UseSetting("Backups:Folder", _folder)
            .UseSetting("Backups:Passphrase", Passphrase)
            .UseSetting("Backups:ToolsFolder", PostgresTools.Folder));
        app.CreateClient().Dispose(); // starts the app, which migrates
    }

    protected async Task SetPasswordAsync(string database, string password)
    {
        await using var db = Fixture.CreateDb(database);
        await PasswordReset.SetPasswordAsync(db, password, TimeProvider.System);
    }

    protected async Task<bool> PasswordWorksAsync(string database, string password)
    {
        await using var db = Fixture.CreateDb(database);
        var owner = await db.Owner.SingleAsync();
        return new PasswordHasher<Owner>().VerifyHashedPassword(owner, owner.PasswordHash!, password)
            != PasswordVerificationResult.Failed;
    }

    protected string Touch(BackupFile file)
    {
        File.WriteAllText(Path.Combine(_folder, file.Name), "old backup");
        return file.Name;
    }

    protected sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

/// <summary>Restoring a backup</summary>
public class BackupRestoreTests(ApiFixture fixture) : BackupTestBase(fixture)
{
    [Fact]
    public async Task Restoring_a_backup_brings_back_the_data_and_saves_the_data_from_before()
    {
        var database = await Fixture.CopyDatabaseAsync();
        await SetPasswordAsync(database, "password at backup time");
        var backups = Backups(database);
        var backup = await backups.CreateAsync(BackupReason.Daily);
        await SetPasswordAsync(database, "password changed later");

        var safetyBackup = await backups.RestoreAsync(backup);

        Assert.True(await PasswordWorksAsync(database, "password at backup time"));
        Assert.Equal(BackupReason.BeforeRestore, BackupFile.TryParse(safetyBackup)!.Reason);
        Assert.True(File.Exists(Path.Combine(_folder, safetyBackup)));
    }

    [Fact]
    public async Task Restore_with_the_wrong_passphrase_changes_nothing()
    {
        var database = await Fixture.CopyDatabaseAsync();
        await SetPasswordAsync(database, "password at backup time");
        var backup = await Backups(database).CreateAsync(BackupReason.Daily);
        await SetPasswordAsync(database, "current password");

        await Assert.ThrowsAsync<BackupException>(() => Backups(database, passphrase: "wrong").RestoreAsync(backup));

        Assert.True(await PasswordWorksAsync(database, "current password"));
    }

    [Fact]
    public async Task Restoring_an_old_backup_does_not_delete_it()
    {
        var database = await Fixture.CopyDatabaseAsync();
        var now = DateTimeOffset.UtcNow;
        var old = await Backups(database, new FixedClock(now.AddDays(-60))).CreateAsync(BackupReason.Daily);
        foreach (var days in Enumerable.Range(1, 12))
            Touch(BackupFile.Create(now.AddDays(-days), BackupReason.Daily));

        await Backups(database).RestoreAsync(old);

        Assert.True(File.Exists(Path.Combine(_folder, old)));
    }

    [Fact]
    public async Task Restore_works_while_the_app_keeps_connecting_and_after_an_earlier_one_was_cut_off()
    {
        var database = await Fixture.CopyDatabaseAsync();
        await SetPasswordAsync(database, "password at backup time");
        var backup = await Backups(database).CreateAsync(BackupReason.Daily);
        await SetPasswordAsync(database, "password changed later");
        var name = new Npgsql.NpgsqlConnectionStringBuilder(database).Database;
        // A restore cut off before its last step leaves the replaced database behind
        await using (var connection = new Npgsql.NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{name}_replaced\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        using var stop = new CancellationTokenSource();
        var busy = Enumerable.Range(0, 4).Select(_ => Task.Run(() => KeepConnectingAsync(database, stop.Token))).ToList();
        try
        {
            await Backups(database).RestoreAsync(backup);
        }
        finally
        {
            await stop.CancelAsync();
            await Task.WhenAll(busy);
        }

        Npgsql.NpgsqlConnection.ClearAllPools();
        Assert.True(await PasswordWorksAsync(database, "password at backup time"));
        await using var check = Fixture.CreateDb();
        Assert.Equal([name!], await check.Database.SqlQueryRaw<string>("SELECT datname::text AS \"Value\" FROM pg_database")
            .Where(d => d.StartsWith(name!)).ToListAsync());
    }

    [Fact]
    public async Task Restore_command_works_when_the_database_cannot_be_migrated()
    {
        var database = await Fixture.CopyDatabaseAsync();
        await SetPasswordAsync(database, "password at backup time");
        var backup = await Backups(database).CreateAsync(BackupReason.Daily);
        await SetPasswordAsync(database, "password changed later");
        // Without its history every migration runs again, and the first one fails on tables that exist
        await using (var db = Fixture.CreateDb(database))
            await db.Database.ExecuteSqlRawAsync("DELETE FROM \"__EFMigrationsHistory\"");

        var typed = Console.In;
        Console.SetIn(new StringReader("yes"));
        try
        {
            string[] arguments = [RestoreCommand.CommandName, backup, $"--ConnectionStrings:Default={database}", $"--Backups:Folder={_folder}",
                $"--Backups:Passphrase={Passphrase}", $"--Backups:ToolsFolder={PostgresTools.Folder}"];
            Assert.Equal(0, typeof(Program).Assembly.EntryPoint!.Invoke(null, [arguments]));
        }
        finally
        {
            Console.SetIn(typed);
        }

        Assert.True(await PasswordWorksAsync(database, "password at backup time"));
    }
}

/// <summary>Making and keeping backups</summary>
public class BackupTests(ApiFixture fixture) : BackupTestBase(fixture)
{
    [Fact]
    public async Task Backup_file_is_encrypted_with_the_passphrase()
    {
        var database = await Fixture.CopyDatabaseAsync();

        var backup = await Backups(database).CreateAsync(BackupReason.Daily);

        var file = await File.ReadAllBytesAsync(Path.Combine(_folder, backup));
        Assert.Equal("PGDMP"u8.ToArray(), BackupEncryption.Decrypt(file, Passphrase)[..5]); // pg_dump's custom format
    }

    [Fact]
    public async Task Backups_older_than_30_days_are_deleted_after_a_new_backup_succeeds()
    {
        var database = await Fixture.CopyDatabaseAsync();
        var now = DateTimeOffset.Parse("2026-12-14T18:00Z");
        var old = Touch(BackupFile.Create(now.AddDays(-31), BackupReason.Daily));
        var recent = Enumerable.Range(20, 10).Select(days => Touch(BackupFile.Create(now.AddDays(-days), BackupReason.Daily))).ToList();

        var created = await Backups(database, new FixedClock(now)).CreateAsync(BackupReason.Daily);

        Assert.Equal([created, .. recent], Backups(database).List().Select(file => file.Name));
        Assert.False(File.Exists(Path.Combine(_folder, old)));
    }

    [Fact]
    public async Task The_newest_10_backups_are_kept_however_old_so_a_new_PCs_first_backup_leaves_those_copied_to_it()
    {
        var database = await Fixture.CopyDatabaseAsync();
        var now = DateTimeOffset.Parse("2026-12-14T18:00Z");
        var copied = Enumerable.Range(35, 10).Select(days => Touch(BackupFile.Create(now.AddDays(-days), BackupReason.Daily))).ToList();

        var created = await Backups(database, new FixedClock(now)).CreateAsync(BackupReason.Daily);

        Assert.Equal([created, .. copied.Take(9)], Backups(database).List().Select(file => file.Name));
    }

    [Fact]
    public async Task Existing_database_is_backed_up_before_a_migration()
    {
        var database = await Fixture.CreateDatabaseAsync();
        await using (var db = Fixture.CreateDb(database))
            await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().First());

        await StartAppAsync(database);

        Assert.Contains(Backups(database).List(), file => file.Reason == BackupReason.BeforeMigration);
    }

    [Fact]
    public async Task New_empty_database_is_not_backed_up_before_its_first_migration()
    {
        var database = await Fixture.CreateDatabaseAsync();

        await StartAppAsync(database);

        Assert.DoesNotContain(Backups(database).List(), file => file.Reason == BackupReason.BeforeMigration);
    }

    [Fact]
    public async Task D214_Backing_up_now_saves_a_backup_that_shows_as_the_newest()
    {
        var (app, browser) = await Fixture.CreateOwnAppAsync(
            ("Backups:Folder", _folder), ("Backups:Passphrase", Passphrase), ("Backups:ToolsFolder", PostgresTools.Folder ?? ""));
        await using var _ = app;
        using var __ = browser;

        var made = await browser.SendOkAsync<BackupStatusResponse>(HttpMethod.Post, "/api/backups");
        var newest = await browser.GetFromJsonAsync<BackupStatusResponse>("/api/backups/newest");

        Assert.True(newest!.On);
        Assert.Equal(made, newest);
        Assert.InRange(newest.CreatedAt!.Value, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow);
        Assert.True(newest.SizeBytes > 0);
        Assert.Contains(Backups("unused").List(), file => file.Reason == BackupReason.Manual);
    }

    [Fact]
    public async Task D214_With_backups_off_there_is_no_newest_backup_and_none_can_be_made()
    {
        using var browser = await Fixture.CreateSignedInBrowserAsync();

        var newest = await browser.GetFromJsonAsync<BackupStatusResponse>("/api/backups/newest");

        Assert.Equal(new BackupStatusResponse(false, null, null), newest);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.SendAsync(HttpMethod.Post, "/api/backups")).StatusCode);
    }
}

/// <summary>PostgreSQL tools folder: the Windows install, else PATH</summary>
internal static class PostgresTools
{
    private const string WindowsFolder = @"C:\Program Files\PostgreSQL\18\bin";

    public static string? Folder => OperatingSystem.IsWindows() && Directory.Exists(WindowsFolder) ? WindowsFolder : null;
}
