using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Who money went to or came from, with an optional usual category</summary>
public sealed class Payee : Record
{
    public string Name { get; private set; } = "";
    public Guid? DefaultCategoryId { get; private set; }

    /// <summary>The account its transactions usually move money to or from; a payee has this or a usual category, never both</summary>
    public Guid? TransferAccountId { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }
    public Guid? MergedIntoId { get; private set; }

    public bool IsArchived => ArchivedAt is not null;

    private Payee() { }

    public static Payee Create(Guid id, string name, Category? defaultCategory)
    {
        var payee = new Payee { Id = id };
        payee.Update(name, defaultCategory);
        return payee;
    }

    /// <summary>The usual category it already has may stay even if archived since, but a new one must be active</summary>
    public void Update(string name, Category? defaultCategory)
    {
        Name = Names.Clean(name);
        if (defaultCategory?.Id != DefaultCategoryId)
            SetDefaultCategory(defaultCategory);
    }

    public void SetDefaultCategory(Category? category)
    {
        if (category is not null && (category.IsBuiltIn || category.IsArchived))
            throw new LedgerRuleException("defaultCategoryId", "Pick an active income or spending category");
        DefaultCategoryId = category?.Id;
        if (category is not null)
            TransferAccountId = null;
    }

    /// <summary>Makes the account the usual one for transfers, which replaces a usual category</summary>
    public void SetTransferAccount(Account account)
    {
        if (account.ArchivedAt is not null)
            throw new LedgerRuleException("transferAccountId", "This account is archived; restore it first");
        TransferAccountId = account.Id;
        DefaultCategoryId = null;
    }

    /// <summary>Puts the usual category and transfer account back as they were, even if they have been archived since</summary>
    internal void RestoreUsual(Guid? categoryId, Guid? transferAccountId)
    {
        DefaultCategoryId = categoryId;
        TransferAccountId = transferAccountId;
    }

    /// <summary>A usual category that was merged moves to the category it was merged into</summary>
    public void MoveDefaultCategory(Category into) => DefaultCategoryId = into.Id;

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore()
    {
        if (MergedIntoId is not null)
            throw new LedgerRuleException("id", "A merged payee can't be restored");
        ArchivedAt = null;
    }

    /// <summary>Restores the payee because its name was used again, keeping what it usually is unless a category comes with the name</summary>
    public void BringBack(string name, Category? category)
    {
        Restore();
        Name = Names.Clean(name);
        if (category is not null)
            SetDefaultCategory(category);
    }

    /// <summary>Marks this payee as merged; the caller moves its transactions to the target</summary>
    public void MergeInto(Payee target, DateTimeOffset now)
    {
        if (target.Id == Id)
            throw new LedgerRuleException("intoId", "Pick a different payee to merge into");
        if (target.IsArchived)
            throw new LedgerRuleException("intoId", "Merge into an active payee");

        if (target.DefaultCategoryId is null && target.TransferAccountId is null)
            (target.DefaultCategoryId, target.TransferAccountId) = (DefaultCategoryId, TransferAccountId);
        MergedIntoId = target.Id;
        ArchivedAt ??= now;
    }
}
