namespace FinanceTracker.Api.Modules.Ledger.Domain;

public sealed partial class Transaction
{
    /// <summary>The entry an account starts with; it is never income</summary>
    public static Transaction CreateOpeningBalance(
        Guid id, Account account, OpeningBalance opening, Category openingCategory, int nextDayOrder)
    {
        if (openingCategory.Role != CategoryRole.OpeningBalance)
            throw new InvalidOperationException("An opening balance uses the built-in Opening balance category");

        var transaction = new Transaction { Id = id };
        transaction.Place(account, opening.Date, nextDayOrder);
        transaction.Amount = opening.Amount;
        transaction.SetSingleLine(openingCategory.Id);
        return transaction;
    }

    public void UpdateOpeningBalance(Account account, OpeningBalance opening, int nextDayOrder)
    {
        if (opening.Amount == Amount && opening.Date == Date)
            return;

        Place(account, opening.Date, nextDayOrder);
        Amount = opening.Amount;
        SetSingleLine(Lines.Single().CategoryId!.Value);
    }

    /// <summary>Moves the opening balance to the day before the oldest confirmed transaction, less what lies before the old start, so today's balance stays as entered</summary>
    public void StartBeforeHistory(Account account, DateOnly? oldest, decimal amountBeforeStart, int nextDayOrder)
    {
        if (oldest is not { } first || first >= Date)
            throw new LedgerRuleException("id", "Nothing confirmed is older than the account's start");
        UpdateOpeningBalance(account, new OpeningBalance(Amount - amountBeforeStart, first.AddDays(-1)), nextDayOrder);
    }

    /// <summary>Closes the gap between the balance as of today and the real one; never income or spending</summary>
    public static Transaction CreateBalanceAdjustment(
        Guid id, Account account, decimal realBalance, decimal balanceToday, DateOnly today, Category adjustmentCategory, int nextDayOrder)
    {
        if (adjustmentCategory.Role != CategoryRole.BalanceAdjustment)
            throw new InvalidOperationException("An adjustment uses the built-in Balance adjustment category");

        var transaction = new Transaction { Id = id };
        transaction.Place(account, today, nextDayOrder);
        transaction.Amount = Money.Cents(realBalance, "balance") - balanceToday;
        if (transaction.Amount == 0)
            throw new LedgerRuleException("balance", "That is already the balance");
        transaction.SetSingleLine(adjustmentCategory.Id);
        return transaction;
    }

    /// <summary>An opening balance or an adjustment: made to match a balance, not something that happened at the bank</summary>
    public bool IsBalanceEntry(IReadOnlyDictionary<Guid, Category> categories) =>
        Lines.Any(l => l.CategoryId is { } id && categories.TryGetValue(id, out var category)
            && category.Role is CategoryRole.OpeningBalance or CategoryRole.BalanceAdjustment);

    public bool IsOpeningBalance(IReadOnlyDictionary<Guid, Category> categories) =>
        Lines.Any(l => l.CategoryId is { } id && categories.TryGetValue(id, out var category) && category.Role == CategoryRole.OpeningBalance);
}
