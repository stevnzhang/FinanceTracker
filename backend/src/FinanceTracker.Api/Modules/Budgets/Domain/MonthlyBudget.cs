namespace FinanceTracker.Api.Modules.Budgets.Domain;

/// <summary>The budget's arithmetic; a total that needs an amount nobody has set or can estimate is empty</summary>
public static class MonthlyBudget
{
    private const decimal SavedShare = 0.15m;

    /// <summary>The spending budget until one is set: what income leaves after bills and savings</summary>
    public static decimal? DefaultSpending(decimal? income, decimal? bills) =>
        income * (1 - SavedShare) - bills is { } left ? Math.Max(0, decimal.Round(left, 2, MidpointRounding.AwayFromZero)) : null;

    /// <summary>What the limits leave of the spending budget, never below zero</summary>
    public static decimal? EverythingElse(decimal? spending, decimal limits) => spending is { } whole ? Math.Max(0, whole - limits) : null;

    public static decimal? LeftForSavings(decimal? income, decimal? bills, decimal? spendingBudget) => income - bills - spendingBudget;

    /// <summary>What can be spent on each remaining day, today included, rounded down to the cent; nothing once over</summary>
    public static decimal PerDay(decimal leftToSpend, DateOnly today)
    {
        var days = DateTime.DaysInMonth(today.Year, today.Month) - today.Day + 1;
        return leftToSpend <= 0 ? 0 : decimal.Round(leftToSpend / days, 2, MidpointRounding.ToZero);
    }
}
