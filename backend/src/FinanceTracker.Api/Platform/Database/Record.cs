namespace FinanceTracker.Api.Platform.Database;

/// <summary>Base for every data record: client-made id, timestamps, soft delete, and a change log entry for every edit</summary>
public abstract class Record
{
    public Guid Id { get; init; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
