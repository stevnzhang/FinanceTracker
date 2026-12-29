namespace FinanceTracker.Api.Modules.Budgets.Domain;

/// <summary>An amount that applies from Month on, until a later row replaces it</summary>
public interface IMonthlyAmount
{
    DateOnly Month { get; }
    decimal? Amount { get; set; }
}
