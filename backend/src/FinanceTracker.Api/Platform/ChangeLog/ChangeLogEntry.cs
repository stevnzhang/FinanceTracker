using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Platform.ChangeLog;

/// <summary>One changed field of one record, append-only and written in the same transaction as the change</summary>
public sealed class ChangeLogEntry
{
    public Guid Id { get; init; }
    public required string EntityType { get; init; }
    public Guid EntityId { get; init; }
    public required string Field { get; init; }
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }

    /// <summary>Manual, Rule, Sync, or Import:&lt;batch id&gt;</summary>
    public required string Source { get; init; }

    public DateTimeOffset ChangedAt { get; init; }
}

internal sealed class ChangeLogEntryConfiguration : IEntityTypeConfiguration<ChangeLogEntry>
{
    public void Configure(EntityTypeBuilder<ChangeLogEntry> entry)
    {
        entry.ToTable("ChangeLog", table => table.HasCheckConstraint(
            "CK_ChangeLog_Source",
            "\"Source\" IN ('Manual', 'Rule', 'Sync') OR \"Source\" LIKE 'Import:%'"));
        entry.HasKey(e => e.Id);
        entry.Property(e => e.Id).ValueGeneratedNever();
        entry.HasIndex(e => new { e.EntityType, e.EntityId });
    }
}
