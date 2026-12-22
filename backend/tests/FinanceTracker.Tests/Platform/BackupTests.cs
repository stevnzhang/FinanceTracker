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

/// <summary>Real backups and restores with pg_dump and pg_restore, which must be installed on this PC</summary>
[Collection("Api")]
public class BackupTests(ApiFixture fixture) : IDisposable
{
    private const string Passphrase = "test passphrase";
    private readonly string _folder = Directory.CreateTempSubdirectory("financetracker-backups-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Restoring_a_backup_brings_back_the_data_and_saves_the_data_from_before()
    {
        var database = await CreateMigratedDatabaseAsync();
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
    public async Task Backup_file_is_encrypted_with_the_passphrase()
    {
        var database = await CreateMigratedDatabaseAsync();

        var backup = await Backups(database).CreateAsync(BackupReason.Daily);

        var file = await File.ReadAllBytesAsync(Path.Combine(_folder, backup));
        Assert.Equal("PGDMP"u8.ToArray(), BackupEncryption.Decrypt(file, Passphrase)[..5]); // pg_dump's custom format
    }

    [Fact]
    public async Task Restore_with_the_wrong_passphrase_changes_nothing()
    {
        var database = await CreateMigratedDatabaseAsync();
        await SetPasswordAsync(database, "password at backup time");
        var backup = await Backups(database).CreateAsync(BackupReason.Daily);
        await SetPasswordAsync(database, "current password");

        await Assert.ThrowsAsync<BackupException>(() => Backups(database, passphrase: "wrong").RestoreAsync(backup));

        Assert.True(await PasswordWorksAsync(database, "current password"));
    }

    [Fact]
    public async Task Backups_older_than_30_days_are_deleted_after_a_new_backup_succeeds()
    {
        var database = await CreateMigratedDatabaseAsync();
        var now = DateTimeOffset.Parse("2026-12-14T18:00Z");
        var old = Touch(BackupFile.Create(now.AddDays(-31), BackupReason.Daily));
        var recent = Touch(BackupFile.Create(now.AddDays(-29), BackupReason.Daily));

        var created = await Backups(database, new FixedClock(now)).CreateAsync(BackupReason.Daily);

        Assert.Equal([created, recent], Backups(database).List().Select(file => file.Name));
        Assert.False(File.Exists(Path.Combine(_folder, old)));
    }

    [Fact]
    public async Task Existing_database_is_backed_up_before_a_migration()
    {
        var database = await fixture.CreateDatabaseAsync();
        await using (var db = fixture.CreateDb(database))
            await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().First());

        await StartAppAsync(database);

        Assert.Contains(Backups(database).List(), file => file.Reason == BackupReason.BeforeMigration);
    }

    [Fact]
    public async Task New_empty_database_is_not_backed_up_before_its_first_migration()
    {
        var database = await fixture.CreateDatabaseAsync();

        await StartAppAsync(database);

        Assert.DoesNotContain(Backups(database).List(), file => file.Reason == BackupReason.BeforeMigration);
    }

    [Fact]
    public async Task D214_Backing_up_now_saves_a_backup_that_shows_as_the_newest()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync(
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
        using var browser = await fixture.CreateSignedInBrowserAsync();

        var newest = await browser.GetFromJsonAsync<BackupStatusResponse>("/api/backups/newest");

        Assert.Equal(new BackupStatusResponse(false, null, null), newest);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.SendAsync(HttpMethod.Post, "/api/backups")).StatusCode);
    }

    private DatabaseBackups Backups(string database, TimeProvider? clock = null, string passphrase = Passphrase) =>
        new(database,
            new BackupOptions { Folder = _folder, Passphrase = passphrase, ToolsFolder = PostgresTools.Folder },
            clock ?? TimeProvider.System,
            NullLogger<DatabaseBackups>.Instance);

    private async Task StartAppAsync(string database)
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Default", database)
            .UseSetting("Backups:Folder", _folder)
            .UseSetting("Backups:Passphrase", Passphrase)
            .UseSetting("Backups:ToolsFolder", PostgresTools.Folder));
        app.CreateClient().Dispose(); // starts the app, which migrates
    }

    private async Task<string> CreateMigratedDatabaseAsync()
    {
        var database = await fixture.CreateDatabaseAsync();
        await using var db = fixture.CreateDb(database);
        await db.Database.MigrateAsync();
        return database;
    }

    private async Task SetPasswordAsync(string database, string password)
    {
        await using var db = fixture.CreateDb(database);
        await PasswordReset.SetPasswordAsync(db, password, TimeProvider.System);
    }

    private async Task<bool> PasswordWorksAsync(string database, string password)
    {
        await using var db = fixture.CreateDb(database);
        var owner = await db.Owner.SingleAsync();
        return new PasswordHasher<Owner>().VerifyHashedPassword(owner, owner.PasswordHash!, password)
            != PasswordVerificationResult.Failed;
    }

    private string Touch(BackupFile file)
    {
        File.WriteAllText(Path.Combine(_folder, file.Name), "old backup");
        return file.Name;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

/// <summary>PostgreSQL tools folder: the Windows install, else PATH</summary>
internal static class PostgresTools
{
    private const string WindowsFolder = @"C:\Program Files\PostgreSQL\18\bin";

    public static string? Folder => OperatingSystem.IsWindows() && Directory.Exists(WindowsFolder) ? WindowsFolder : null;
}
