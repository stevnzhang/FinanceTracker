using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Whether the name holds the keyword or is the keyword</summary>
public enum NameMatch { Contains, Exactly }

/// <summary>How a charge compares with the amount; Between includes both ends</summary>
public enum AmountMatch { Equal, Between, Less, Greater }

public enum MoneyDirection { Any, Out, In }

/// <summary>Files charges like one you picked: every condition must hold, and it sets a category, a payee, an ignore level or tags</summary>
public sealed class CategorizationRule : Record
{
    public const int MaxKeywordLength = 100;

    public string? Keyword { get; private set; }
    public NameMatch NameMatch { get; private set; }

    /// <summary>Compared without sign</summary>
    public decimal? Amount { get; private set; }

    public AmountMatch AmountMatch { get; private set; }

    /// <summary>The upper end of Between</summary>
    public decimal? AmountTo { get; private set; }

    public MoneyDirection Direction { get; private set; }

    public Guid? AccountId { get; private set; }

    /// <summary>Only charges dated later than this</summary>
    public DateOnly? After { get; private set; }

    public Guid? CategoryId { get; private set; }
    public Guid? PayeeId { get; private set; }
    public IgnoredFrom Ignore { get; private set; }
    public Guid[] TagIds { get; private set; } = [];

    private CategorizationRule() { }

    public static CategorizationRule Create(Guid id) => new() { Id = id };

    /// <summary>The conditions, which are enough to find matches; a name or an amount is needed</summary>
    public void SetConditions(
        string? name, decimal? amount, Guid? accountId, DateOnly? after, NameMatch nameMatch = NameMatch.Contains,
        AmountMatch amountMatch = AmountMatch.Equal, decimal? amountTo = null, MoneyDirection direction = MoneyDirection.Any)
    {
        var keyword = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        if (keyword is null && amount is null)
            throw new LedgerRuleException("keyword", "Enter a name or an amount");
        if (keyword?.Length > MaxKeywordLength)
            throw new LedgerRuleException("keyword", $"Use at most {MaxKeywordLength} characters");

        decimal? from = amount is { } value ? Math.Abs(Money.Cents(value, "amount")) : null;
        decimal? to = null;
        if (from is not null && amountMatch == AmountMatch.Between)
        {
            to = amountTo is { } end ? Math.Abs(Money.Cents(end, "amountTo")) : throw new LedgerRuleException("amountTo", "Enter both amounts");
            if (to < from)
                throw new LedgerRuleException("amountTo", "The second amount must be the larger one");
        }

        Keyword = keyword;
        NameMatch = nameMatch;
        Amount = from;
        AmountMatch = from is null ? AmountMatch.Equal : amountMatch;
        AmountTo = to;
        Direction = direction;
        AccountId = accountId;
        After = after;
    }

    /// <summary>A category it already has may stay even if archived since, but a new one must be active</summary>
    public void SetEffects(Category? category, Payee? payee, IgnoredFrom ignore, IEnumerable<Guid>? tagIds = null)
    {
        var tags = Tag.Replaced(TagIds, tagIds ?? []);
        if (category is not null && category.Id != CategoryId && (category.IsBuiltIn || category.IsArchived))
            throw new LedgerRuleException("categoryId", "Pick an active category");
        if (category is null && payee is null && ignore == IgnoredFrom.None && tags.Length == 0)
            throw new LedgerRuleException("categoryId", "Pick a category, a name, an ignore level or a tag");

        CategoryId = category?.Id;
        PayeeId = payee?.Id;
        Ignore = ignore;
        TagIds = tags;
    }

    /// <summary>For a charge that is arriving; past ones are found by the same conditions in the database</summary>
    public bool Matches(string? bankName, string payeeName, decimal amount, Guid accountId, DateOnly date) =>
        (Keyword is null || Named(bankName, Keyword) || Named(payeeName, Keyword))
        && AmountHolds(Math.Abs(amount))
        && (Direction == MoneyDirection.Any || (Direction == MoneyDirection.Out ? amount < 0 : amount > 0))
        && (AccountId is null || accountId == AccountId)
        && (After is null || date > After);

    private bool Named(string? name, string keyword) => NameMatch == NameMatch.Exactly
        ? string.Equals(name, keyword, StringComparison.OrdinalIgnoreCase)
        : name?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true;

    private bool AmountHolds(decimal size) => Amount is null || AmountMatch switch
    {
        AmountMatch.Between => size >= Amount && size <= AmountTo,
        AmountMatch.Less => size < Amount,
        AmountMatch.Greater => size > Amount,
        _ => size == Amount,
    };

    /// <summary>Used when its category is merged into another</summary>
    public void MoveToCategory(Category into) => CategoryId = into.Id;

    /// <summary>Used when its payee is merged into another</summary>
    public void MoveToPayee(Payee into) => PayeeId = into.Id;
}
