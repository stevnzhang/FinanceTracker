using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Recurring.Domain;

public enum RecurringType { Bill, Income, CardPayment, Transfer }

/// <summary>What the owner changed about a detected group; everything else is worked out each time</summary>
public sealed class RecurringSetting : Record
{
    /// <summary>The group's key; rewritten when its payee was merged</summary>
    public string Key { get; set; } = "";
    public bool Hidden { get; set; }
    public RecurringType? Type { get; set; }
    public Guid? CategoryId { get; set; }
    public RecurringFrequency? Frequency { get; set; }

    /// <summary>Positive whatever the direction</summary>
    public decimal? Amount { get; set; }

    public DateOnly? NextDate { get; set; }

    /// <summary>The last charge's date when NextDate was set; a newer charge retires it</summary>
    public DateOnly? NextDateAfter { get; set; }
}
