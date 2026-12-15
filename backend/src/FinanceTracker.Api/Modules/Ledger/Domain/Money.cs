namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Amount checks: whole cents only, and nothing larger than the database can hold</summary>
internal static class Money
{
    private const decimal Limit = 1_000_000_000_000m;

    public static decimal Cents(decimal amount, string field)
    {
        if (decimal.Round(amount, 2) != amount)
            throw new LedgerRuleException(field, "Use whole cents (at most 2 decimal places)");
        if (Math.Abs(amount) >= Limit)
            throw new LedgerRuleException(field, "That amount is too large");
        return amount;
    }
}
