namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>What a line is at a glance, from its category's kind; opening balances and adjustments are none of these</summary>
public enum TransactionType { Spending, Income, Transfer }

public static class TransactionTypes
{
    /// <summary>A line with no category counts as spending, as in every report</summary>
    public static TransactionType? Of(Category? category) => category?.Kind switch
    {
        null or CategoryKind.Expense => TransactionType.Spending,
        CategoryKind.Income => TransactionType.Income,
        CategoryKind.Transfer => TransactionType.Transfer,
        _ => null,
    };

    /// <summary>The categories of that type; lines with no category are spending too</summary>
    public static Guid[] CategoryIds(IEnumerable<Category> categories, TransactionType type) =>
        categories.Where(c => Of(c) == type).Select(c => c.Id).ToArray();
}
