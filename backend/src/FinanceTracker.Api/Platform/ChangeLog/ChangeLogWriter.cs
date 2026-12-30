using System.Globalization;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace FinanceTracker.Api.Platform.ChangeLog;

/// <summary>Turns pending record changes into change log entries, one per changed field, and stamps their times</summary>
internal static class ChangeLogWriter
{
    private static readonly HashSet<string> NotLogged = [nameof(Record.Id), nameof(Record.CreatedAt), nameof(Record.UpdatedAt), "ProtectedAccessToken", "Cursor"];

    public static List<ChangeLogEntry> Collect(ChangeTracker tracker, string source, DateTimeOffset now)
    {
        tracker.DetectChanges();
        var log = new List<ChangeLogEntry>();

        foreach (var entry in tracker.Entries<Record>().ToList())
        {
            var created = entry.State == EntityState.Added;
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.UpdatedAt = now;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    break;
                case EntityState.Deleted:
                    throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} records are never deleted; set DeletedAt instead");
                default:
                    continue;
            }

            foreach (var property in entry.Properties)
            {
                if (NotLogged.Contains(property.Metadata.Name))
                    continue;
                if (created ? property.CurrentValue is null or Guid[] { Length: 0 } : !property.IsModified || Equals(property.OriginalValue, property.CurrentValue))
                    continue;

                log.Add(new ChangeLogEntry
                {
                    Id = Guid.CreateVersion7(),
                    EntityType = entry.Metadata.ClrType.Name,
                    EntityId = entry.Entity.Id,
                    Field = property.Metadata.Name,
                    OldValue = created ? null : Format(property.OriginalValue),
                    NewValue = Format(property.CurrentValue),
                    Source = source,
                    ChangedAt = now,
                });
            }
        }
        return log;
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        bool flag => flag ? "true" : "false",
        DateTimeOffset time => time.ToString("O", CultureInfo.InvariantCulture),
        Guid[] ids => string.Join(",", ids),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };
}
