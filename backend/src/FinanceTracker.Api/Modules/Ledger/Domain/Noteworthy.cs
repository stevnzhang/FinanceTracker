namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Why a charge is worth a look before the others</summary>
public enum NoteworthyReason { NoCategory, Payday, Zelle, NewPayee, LargerThanUsual }

public static class Noteworthy
{
    /// <summary>How many days back the review cards look, today included</summary>
    public const int Days = 14;

    /// <summary>Smaller spending is never unusual</summary>
    public const decimal LargeFrom = 100m;

    /// <summary>The first reason that fits, or null for an ordinary charge; earlier holds what was spent at the payee before</summary>
    public static NoteworthyReason? Of(Transaction transaction, IReadOnlyDictionary<Guid, Category> categories, string? payeeName, IReadOnlyCollection<decimal> earlier)
    {
        // Your own transfers, opening balances and adjustments are never noteworthy
        var lines = transaction.Lines.Select(l => l.CategoryId is { } id ? categories[id] : null).ToList();
        if (transaction.IsTransfer || lines.Any(c => c?.Role is not null))
            return null;
        if (lines.Contains(null))
            return NoteworthyReason.NoCategory;
        if (transaction.Amount > 0)
            return lines.Any(c => c is { Kind: CategoryKind.Income, Icon: PaydayIcon }) ? NoteworthyReason.Payday : IsZelle(transaction, payeeName);
        if (IsZelle(transaction, payeeName) is { } zelle)
            return zelle;
        if (-transaction.Amount < LargeFrom || lines.Any(c => TransactionTypes.Of(c) != TransactionType.Spending))
            return null;
        if (earlier.Count == 0)
            return NoteworthyReason.NewPayee;
        return -transaction.Amount > 2 * Median(earlier) ? NoteworthyReason.LargerThanUsual : null;
    }

    // The built-in Paycheck category can be renamed, so its icon says what it is
    private const string PaydayIcon = "paycheck";

    private static NoteworthyReason? IsZelle(Transaction transaction, string? payeeName) =>
        $"{transaction.BankName} {payeeName}".Contains("zelle", StringComparison.OrdinalIgnoreCase) ? NoteworthyReason.Zelle : null;

    private static decimal Median(IReadOnlyCollection<decimal> amounts)
    {
        var sorted = amounts.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
