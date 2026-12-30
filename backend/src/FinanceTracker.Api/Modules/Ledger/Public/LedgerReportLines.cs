namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>
/// The ledger's read model for reports: one row per line of a transaction that isn't deleted or waiting for review, so every report counts the same rows;
/// columns: TransactionId, AccountId, PayeeId (null for a transfer), IgnoredFrom (None, Budget or Everything), Date, DayOrder, TransferGroupId, TransferAccountId, CategoryId (null for Uncategorized),
/// IsPending (not posted by the bank yet, so in no balance), Kind (Income, Expense, Transfer or Equity), IsFixed, Amount,
/// AccountCountsAsSaving, TransferAccountCountsAsSaving, AccountClass (Asset or Liability), AccountBankBalance (the bank's number while one is connected) and TagIds (the line's tags that aren't deleted)
/// </summary>
public static class LedgerReportLines
{
    public const string View = "\"ReportLines\"";

    /// <summary>Keeps the lines income and spending count; balances count every line</summary>
    public const string Counted = "\"IgnoredFrom\" <> 'Everything'";

    /// <summary>Keeps the lines budgets and limits count</summary>
    public const string Budgeted = "\"IgnoredFrom\" = 'None'";
}
