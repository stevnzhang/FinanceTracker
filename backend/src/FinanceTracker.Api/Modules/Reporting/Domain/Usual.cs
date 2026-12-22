namespace FinanceTracker.Api.Modules.Reporting.Domain;

/// <summary>What you normally spend: the average of the complete months before the one compared</summary>
public static class Usual
{
    public const int MonthCount = 6;

    /// <summary>The first day of each month that counts, newest first; a month the ledger starts partway through is left out</summary>
    public static List<DateOnly> MonthsBefore(DateOnly month, DateOnly ledgerStart) =>
        Enumerable.Range(1, MonthCount).Select(i => month.AddMonths(-i)).Where(m => m >= ledgerStart).ToList();

    /// <summary>The average, or nothing to compare with when there are no months</summary>
    public static decimal? Average(IReadOnlyCollection<decimal> amounts) => amounts.Count == 0 ? null : amounts.Average();

    /// <summary>How far an amount is from usual as a fraction (0.25 = 25% more); empty when usual is zero or less, where a percent means nothing</summary>
    public static decimal? Change(decimal amount, decimal? usual) => usual > 0 ? (amount - usual) / usual : null;
}
