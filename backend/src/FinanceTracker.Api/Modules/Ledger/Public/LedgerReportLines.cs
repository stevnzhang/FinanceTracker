namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>
/// The ledger's read model for reports: one row per line of a transaction that isn't deleted or waiting for review, so every report counts the same rows;
/// columns: TransactionId, AccountId, Date, DayOrder, TransferGroupId, TransferAccountId, CategoryId (null for Uncategorized),
/// Kind (Income, Expense, Transfer or Equity), IsFixed, Amount,
/// AccountCountsAsSaving, TransferAccountCountsAsSaving, AccountClass (Asset or Liability) and AccountBankBalance (the bank's number while one is connected)
/// </summary>
public static class LedgerReportLines
{
    public const string View = "\"ReportLines\"";
}
