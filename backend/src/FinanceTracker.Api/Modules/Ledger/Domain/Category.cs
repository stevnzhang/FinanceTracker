using System.Text.RegularExpressions;
using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>How a category counts in reports</summary>
public enum CategoryKind { Income, Expense, Transfer, Equity }

/// <summary>The built-in categories the app itself uses</summary>
public enum CategoryRole { Transfer, OpeningBalance, BalanceAdjustment }

/// <summary>What money was for, from one flat list</summary>
public sealed partial class Category : Record
{
    public string Name { get; private set; } = "";
    public string Icon { get; private set; } = "";
    public CategoryKind Kind { get; private set; }
    public bool IsFixed { get; private set; }
    public CategoryRole? Role { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }
    public Guid? MergedIntoId { get; private set; }

    public bool IsBuiltIn => Role is not null;
    public bool IsArchived => ArchivedAt is not null;

    private Category() { }

    /// <summary>Only Income and Expense categories can be added; Transfer and Equity ones come with the app</summary>
    public static Category Create(Guid id, string name, string icon, CategoryKind kind, bool isFixed)
    {
        var category = new Category { Id = id };
        category.Apply(name, icon, kind, isFixed);
        return category;
    }

    public void Update(string name, string icon, CategoryKind kind, bool isFixed)
    {
        RefuseIfBuiltIn();
        Apply(name, icon, kind, isFixed);
    }

    /// <summary>Hidden from pickers; its history stays</summary>
    public void Archive(DateTimeOffset now)
    {
        RefuseIfBuiltIn();
        ArchivedAt ??= now;
    }

    public void Restore()
    {
        RefuseIfBuiltIn();
        if (MergedIntoId is not null)
            throw new LedgerRuleException("id", "A merged category can't be restored");
        ArchivedAt = null;
    }

    /// <summary>Marks this category as merged; the caller moves its lines and payees to the target</summary>
    public void MergeInto(Category target, DateTimeOffset now)
    {
        RefuseIfBuiltIn();
        if (target.Id == Id)
            throw new LedgerRuleException("intoId", "Pick a different category to merge into");
        if (target.IsBuiltIn || target.IsArchived)
            throw new LedgerRuleException("intoId", "Merge into an active income or spending category");
        if (target.Kind != Kind)
            throw new LedgerRuleException("intoId", "Both categories must be the same kind");

        MergedIntoId = target.Id;
        ArchivedAt ??= now;
    }

    private void Apply(string name, string icon, CategoryKind kind, bool isFixed)
    {
        if (kind is not (CategoryKind.Income or CategoryKind.Expense))
            throw new LedgerRuleException("kind", "Only income and spending categories can be added");
        if (isFixed && kind != CategoryKind.Expense)
            throw new LedgerRuleException("isFixed", "Only spending categories can be fixed");
        if (icon is null || !IconPattern().IsMatch(icon))
            throw new LedgerRuleException("icon", "Pick an icon");

        Name = Names.Clean(name);
        Icon = icon;
        Kind = kind;
        IsFixed = isFixed;
    }

    private void RefuseIfBuiltIn()
    {
        if (IsBuiltIn)
            throw new LedgerRuleException("id", "Built-in categories can't be changed");
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{0,39}$")]
    private static partial Regex IconPattern();
}
