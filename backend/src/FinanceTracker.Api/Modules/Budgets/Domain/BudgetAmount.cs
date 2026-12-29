using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Budgets.Domain;

/// <summary>Spending is the whole spending budget, which category limits share with Everything Else</summary>
public enum BudgetKind { Income, Bills, Spending }

/// <summary>One of the budget's own amounts from Month on, until a later row replaces it; no Amount means it is worked out again from then</summary>
public sealed class BudgetAmount : Record, IMonthlyAmount
{
    public BudgetKind Kind { get; init; }
    public DateOnly Month { get; init; }
    public decimal? Amount { get; set; }

    /// <summary>Why an amount can't be budgeted, or null when it can; unlike a limit it may be nothing</summary>
    public static string? Problem(decimal amount) => amount == 0 ? null : CategoryLimit.Problem(amount);
}
