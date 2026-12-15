namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>
/// The ledger's read model for reports: one row per line of a transaction that isn't deleted, so every report counts the same rows;
/// columns: TransactionId, AccountId, Date, DayOrder, TransferGroupId, TransferAccountId, CategoryId (null for Uncategorized),
/// Kind (Income, Expense, Transfer or Equity, with Uncategorized counted as Expense), IsFixed, Amount,
/// AccountCountsAsSaving, TransferAccountCountsAsSaving and AccountClass (Asset or Liability)
/// </summary>
public static class LedgerReportLines
{
    public const string View = "\"ReportLines\"";
}
