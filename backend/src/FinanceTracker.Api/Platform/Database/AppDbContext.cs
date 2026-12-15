using FinanceTracker.Api.Platform.Auth;
using FinanceTracker.Api.Platform.ChangeLog;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Platform.Database;

/// <summary>The one database context; modules add tables through IEntityTypeConfiguration classes, found automatically</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ChangeLogEntry> ChangeLog => Set<ChangeLogEntry>();
    public DbSet<Owner> Owner => Set<Owner>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
