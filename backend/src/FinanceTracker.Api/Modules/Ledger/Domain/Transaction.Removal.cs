namespace FinanceTracker.Api.Modules.Ledger.Domain;

public sealed partial class Transaction
{
    /// <summary>Soft-deletes a categorized transaction; transfers and opening balances are removed their own way</summary>
    public void Delete(Account account, IReadOnlyDictionary<Guid, Category> categories, DateTimeOffset now)
    {
        if (IsTransfer)
            throw new LedgerRuleException("id", "This is a transfer; delete it as a transfer");
        if (IsOpeningBalance(categories))
            throw new LedgerRuleException("id", "This is the account's opening balance; change it from the account");
        DeleteFrom(account, now);
    }

    /// <summary>Soft-deletes one leg of a transfer being deleted</summary>
    public void DeleteLeg(Account account, DateTimeOffset now)
    {
        if (!IsTransfer)
            throw new InvalidOperationException("Not a transfer leg");
        DeleteFrom(account, now);
    }

    /// <summary>Removes the opening balance of an account that switches to balance tracking</summary>
    public void DeleteOpeningBalance(DateTimeOffset now) => Remove(now);

    /// <summary>Undoes a delete of a categorized transaction; transfers come back their own way and opening balances never do</summary>
    public void Restore(Account account, IReadOnlyDictionary<Guid, Category> categories)
    {
        if (IsTransfer)
            throw new LedgerRuleException("id", "This is a transfer; restore it as a transfer");
        if (_lines.Any(l => l.CategoryId is { } id && categories.TryGetValue(id, out var category) && category.Role == CategoryRole.OpeningBalance))
            throw new LedgerRuleException("id", "This is the account's opening balance; change it from the account");
        RestoreIn(account);
    }

    /// <summary>Undoes the delete of one leg of a transfer being restored</summary>
    public void RestoreLeg(Account account)
    {
        if (!IsTransfer)
            throw new InvalidOperationException("Not a transfer leg");
        RestoreIn(account);
    }

    // Lines removed earlier by an edit stay removed; only those deleted with the transaction come back
    private void RestoreIn(Account account)
    {
        if (DeletedAt is not { } deletedAt)
            return;
        CheckCurrentAccount(account);
        if (account.TrackedBy != TrackedBy.Transactions)
            throw new LedgerRuleException("id", "This account is tracked by its balance, so it has no transactions");
        foreach (var line in _lines.Where(l => l.DeletedAt == deletedAt))
            line.DeletedAt = null;
        DeletedAt = null;
    }

    private void DeleteFrom(Account account, DateTimeOffset now)
    {
        CheckCurrentAccount(account);
        Remove(now);
    }

    /// <summary>Transactions in an archived account stay as they are until it is restored</summary>
    internal void CheckCurrentAccount(Account account)
    {
        if (account.Id != AccountId)
            throw new InvalidOperationException("Wrong account for this transaction");
        if (account.ArchivedAt is not null)
            throw new LedgerRuleException("id", "This account is archived; restore it first");
    }

    internal void Remove(DateTimeOffset now)
    {
        DeletedAt ??= now;
        foreach (var line in _lines)
            line.DeletedAt ??= now;
    }
}
