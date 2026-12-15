using FinanceTracker.Api.Platform.Auth;
using FinanceTracker.Api.Platform.ChangeLog;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Platform.Database;

/// <summary>The one database context; modules add tables through IEntityTypeConfiguration classes, found automatically</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider? clock = null) : DbContext(options)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public DbSet<ChangeLogEntry> ChangeLog => Set<ChangeLogEntry>();
    public DbSet<Owner> Owner => Set<Owner>();

    /// <summary>Who makes the changes saved next: Manual, Rule, Sync or Import:&lt;batch id&gt;</summary>
    public string ChangeSource { get; set; } = "Manual";

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    // The change log rows are saved with the changes, so both commit or neither does
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ChangeLog.AddRange(ChangeLogWriter.Collect(ChangeTracker, ChangeSource, _clock.GetUtcNow()));
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ChangeLog.AddRange(ChangeLogWriter.Collect(ChangeTracker, ChangeSource, _clock.GetUtcNow()));
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }
}
