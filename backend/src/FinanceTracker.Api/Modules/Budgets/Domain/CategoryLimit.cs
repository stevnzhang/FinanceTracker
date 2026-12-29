using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Budgets.Domain;

/// <summary>A category's monthly limit from Month on, until a later row replaces it; no Amount means no limit from then</summary>
public sealed class CategoryLimit : Record, IMonthlyAmount
{
    private const decimal TooLarge = 1_000_000_000_000m;

    public Guid CategoryId { get; init; }
    public DateOnly Month { get; init; }
    public decimal? Amount { get; set; }

    /// <summary>Why an amount can't be a limit, or null when it can</summary>
    public static string? Problem(decimal amount) =>
        amount <= 0 ? "Use an amount above zero"
        : decimal.Round(amount, 2) != amount ? "Use whole cents (at most 2 decimal places)"
        : amount >= TooLarge ? "That amount is too large"
        : null;
}
