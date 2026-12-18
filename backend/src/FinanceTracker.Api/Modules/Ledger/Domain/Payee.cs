using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Who money went to or came from, with an optional usual category</summary>
public sealed class Payee : Record
{
    public string Name { get; private set; } = "";
    public Guid? DefaultCategoryId { get; private set; }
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

    public void Update(string name, Category? defaultCategory)
    {
        Name = Names.Clean(name);
        SetDefaultCategory(defaultCategory);
    }

    public void SetDefaultCategory(Category? category)
    {
        if (category is not null && (category.IsBuiltIn || category.IsArchived))
            throw new LedgerRuleException("defaultCategoryId", "Pick an active income or spending category");
        DefaultCategoryId = category?.Id;
    }

    /// <summary>Puts a usual category back as it was, even if it has been archived since</summary>
    internal void RestoreDefaultCategory(Guid? categoryId) => DefaultCategoryId = categoryId;

    /// <summary>Clears a usual category that was archived, so it isn't suggested any more</summary>
    public void ForgetDefaultCategory() => DefaultCategoryId = null;

    /// <summary>A usual category that was merged moves to the category it was merged into</summary>
    public void MoveDefaultCategory(Category into) => DefaultCategoryId = into.Id;

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore()
    {
        if (MergedIntoId is not null)
            throw new LedgerRuleException("id", "A merged payee can't be restored");
        ArchivedAt = null;
    }

    /// <summary>Marks this payee as merged; the caller moves its transactions to the target</summary>
    public void MergeInto(Payee target, DateTimeOffset now)
    {
        if (target.Id == Id)
            throw new LedgerRuleException("intoId", "Pick a different payee to merge into");
        if (target.IsArchived)
            throw new LedgerRuleException("intoId", "Merge into an active payee");

        target.DefaultCategoryId ??= DefaultCategoryId;
        MergedIntoId = target.Id;
        ArchivedAt ??= now;
    }
}
