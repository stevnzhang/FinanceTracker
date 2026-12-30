using System.Text.RegularExpressions;
using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>One line as entered; a transaction you enter always has a category, only a bank's own charge may have none</summary>
public sealed record LineInput(Guid? CategoryId, decimal Amount, IReadOnlyList<Guid>? TagIds = null);

/// <summary>A foreign purchase's amount in its own currency, kept for reference only</summary>
public sealed record OriginalAmount(decimal Amount, string Currency)
{
    /// <summary>Both parts or neither</summary>
    public static OriginalAmount? From(decimal? amount, string? currency) => (amount, string.IsNullOrWhiteSpace(currency)) switch
    {
        (null, true) => null,
        (null, false) => throw new LedgerRuleException("originalAmount", "Enter the amount in that currency"),
        (_, true) => throw new LedgerRuleException("originalCurrency", "Enter the currency of that amount"),
        ({ } value, false) => new OriginalAmount(value, currency!.Trim().ToUpperInvariant()),
    };
}

/// <summary>What a client sends for an ordinary, categorized transaction</summary>
public sealed record TransactionDetails(
    Account Account, DateOnly Date, decimal Amount, Payee? Payee, string? Notes, OriginalAmount? Original, IReadOnlyList<LineInput> Lines);

/// <summary>A slice of a transaction: one category and one amount</summary>
public sealed class TransactionLine : Record
{
    public Guid TransactionId { get; private set; }
    public int Position { get; private set; }
    public Guid? CategoryId { get; private set; }
    public decimal Amount { get; private set; }

    /// <summary>In the order added; replaced, never mutated</summary>
    public Guid[] TagIds { get; private set; } = [];

    private TransactionLine() { }

    internal TransactionLine(Guid transactionId, int position)
    {
        Id = Guid.CreateVersion7();
        TransactionId = transactionId;
        Position = position;
    }

    internal void Set(Guid? categoryId, decimal amount)
    {
        CategoryId = categoryId;
        Amount = amount;
    }

    public void SetTags(IEnumerable<Guid> tagIds) => TagIds = Tag.Replaced(TagIds, tagIds);

    /// <summary>Used when its category is merged into another</summary>
    public void MoveToCategory(Category into) => CategoryId = into.Id;
}

/// <summary>One movement of money in one account on one date, made of lines that add up to its amount</summary>
public sealed partial class Transaction : Record
{
    public const int MaxNotesLength = 500;
    public const int MaxLines = 50;

    public Guid AccountId { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Amount { get; private set; }
    public Guid? PayeeId { get; private set; }
    public string? Notes { get; private set; }
    public decimal? OriginalAmount { get; private set; }
    public string? OriginalCurrency { get; private set; }

    /// <summary>Position within its day across all accounts, which also decides each account's running balance within that day</summary>
    public int DayOrder { get; private set; }

    /// <summary>An import that hasn't been reviewed yet: it counts in no total and the transaction list leaves it out</summary>
    public bool IsWaiting { get; private set; }

    /// <summary>True once a bank record is part of it, whether it came from a file or merged with an entry you made</summary>
    public bool FromBank { get; private set; }

    /// <summary>What a connected bank calls the payee, set only on a synced charge, whose amount and date are the bank's</summary>
    public string? BankName { get; private set; }
    public bool IsSynced => BankName is not null;

    /// <summary>The bank hasn't posted it yet: it counts as spending or income, but not in balances, which are the bank's</summary>
    public bool IsPending { get; private set; }

    /// <summary>In the Inbox: an import not reviewed yet, or a synced charge that counts but has no category</summary>
    public bool NeedsReview => IsWaiting || Lines.Any(l => l.CategoryId is null);

    /// <summary>Your own entries start reviewed; what a sync filed starts unreviewed</summary>
    public ReviewStatus Review { get; private set; } = ReviewStatus.Reviewed;

    /// <summary>It stays in the list and in balances whatever this says</summary>
    public IgnoredFrom Ignored { get; private set; }

    public Guid? TransferGroupId { get; private set; }

    /// <summary>For a transfer, the account on the other side</summary>
    public Guid? TransferAccountId { get; private set; }

    private readonly List<TransactionLine> _lines = [];

    /// <summary>The lines loaded or added, including any removed in this change</summary>
    public IReadOnlyCollection<TransactionLine> AllLines => _lines;

    public IEnumerable<TransactionLine> Lines => _lines.Where(l => l.DeletedAt is null).OrderBy(l => l.Position);

    public bool IsTransfer => TransferGroupId is not null;

    private Transaction() { }

    public static Transaction CreateCategorized(
        Guid id, TransactionDetails details, IReadOnlyDictionary<Guid, Category> categories, int nextDayOrder)
    {
        var transaction = new Transaction { Id = id };
        transaction.ApplyCategorized(details, categories, nextDayOrder, now: default);
        return transaction;
    }

    /// <summary>Archived categories and payees the transaction already had may stay, but new picks must be active</summary>
    public void UpdateCategorized(
        Account currentAccount, TransactionDetails details, IReadOnlyDictionary<Guid, Category> categories, int nextDayOrder, DateTimeOffset now)
    {
        CheckCurrentAccount(currentAccount);
        if (IsTransfer)
            throw new LedgerRuleException("id", "This is a transfer; change it as a transfer");
        if (IsOpeningBalance(categories))
            throw new LedgerRuleException("id", "This is the account's opening balance; change it from the account");

        RefuseBankChange(details.Date, details.Amount);
        var before = (PayeeId, Categories: Lines.Select(l => l.CategoryId).ToList());
        ApplyCategorized(details, categories, nextDayOrder, now);
        if (PayeeId != before.PayeeId || !Lines.Select(l => l.CategoryId).SequenceEqual(before.Categories))
            Review = Lines.Any(l => l.CategoryId is null) ? ReviewStatus.Unreviewed : ReviewStatus.Reviewed;
    }

    /// <summary>A synced charge always matches the bank, so its amount and date can't be changed by hand</summary>
    private void RefuseBankChange(DateOnly date, decimal amount)
    {
        if (IsSynced && amount != Amount)
            throw new LedgerRuleException("amount", "Your bank sets this amount");
        if (IsSynced && date != Date)
            throw new LedgerRuleException("date", "Your bank sets this date");
    }

    internal static Transaction NewTransferLeg(Guid groupId) => new() { Id = Guid.CreateVersion7(), TransferGroupId = groupId };

    internal void SetTransferLeg(Account account, Account other, DateOnly date, decimal amount, string? notes, Category transfer, int nextDayOrder)
    {
        if (transfer.Role != CategoryRole.Transfer)
            throw new InvalidOperationException("A transfer uses the built-in Transfer category");

        RefuseBankChange(date, amount);
        Place(account, date, nextDayOrder);
        TransferAccountId = other.Id;
        Amount = amount;
        Notes = CleanNotes(notes);
        SetSingleLine(transfer.Id);
    }

    /// <summary>The side an account gets for a transfer that only the other account recorded, waiting for its bank and pending as long as the recorded one is</summary>
    internal Transaction OtherSide(Account account, Account own, Category transfer, int nextDayOrder)
    {
        var side = NewTransferLeg(TransferGroupId!.Value);
        side.SetTransferLeg(account, own, Date, -Amount, Notes, transfer, nextDayOrder);
        side.Review = Review;
        side.IsPending = IsPending;
        return side;
    }

    /// <summary>Leaves it out of budgets, or of every total but balances; a transfer counts in neither, so it can't be ignored</summary>
    public void Ignore(IgnoredFrom from)
    {
        if (IsTransfer && from != IgnoredFrom.None)
            throw new LedgerRuleException("ignored", "A transfer can't be ignored");
        Ignored = from;
    }

    /// <summary>Sets what a rule decides, keeping a split's lines and the review status; true when anything changed</summary>
    public bool ApplyRule(Category? category, Payee? payee, IgnoredFrom ignore, IReadOnlyList<Guid>? tagIds = null)
    {
        var changed = false;
        foreach (var line in Lines)
        {
            var had = line.TagIds;
            line.SetTags(had.Union(tagIds ?? []));
            changed |= line.TagIds != had;
        }
        if (category is not null && Lines.Count() == 1 && Lines.Single().CategoryId != category.Id)
        {
            Lines.Single().Set(category.Id, Amount);
            changed = true;
        }
        if (payee is not null && PayeeId != payee.Id)
        {
            PayeeId = payee.Id;
            changed = true;
        }
        if (ignore != IgnoredFrom.None && Ignored != ignore)
        {
            Ignore(ignore);
            changed = true;
        }
        return changed;
    }

    /// <summary>Used when its payee is merged into another</summary>
    public void MoveToPayee(Payee into) => PayeeId = into.Id;

    private void ApplyCategorized(TransactionDetails details, IReadOnlyDictionary<Guid, Category> categories, int nextDayOrder, DateTimeOffset now)
    {
        var (payee, original) = (details.Payee, details.Original);
        if (payee is not null && payee.IsArchived && payee.Id != PayeeId)
            throw new LedgerRuleException("payeeId", "Pick an active payee");
        if (original is not null && !CurrencyPattern().IsMatch(original.Currency ?? ""))
            throw new LedgerRuleException("originalCurrency", "Use a 3-letter currency code, like JPY");
        if (original is not null && decimal.Round(original.Amount, 4) != original.Amount)
            throw new LedgerRuleException("originalAmount", "Use at most 4 decimal places");

        var amount = Money.Cents(details.Amount, "amount");
        CheckLines(details.Lines, amount, categories);

        Place(details.Account, details.Date, nextDayOrder);
        Amount = amount;
        PayeeId = payee?.Id;
        Notes = CleanNotes(details.Notes);
        OriginalAmount = original?.Amount;
        OriginalCurrency = original?.Currency;
        SetLines(details.Lines, now);
    }

    private void CheckLines(IReadOnlyList<LineInput> lines, decimal amount, IReadOnlyDictionary<Guid, Category> categories)
    {
        if (lines is null || lines.Count == 0)
            throw new LedgerRuleException("lines", "Add at least one line");
        if (lines.Count > MaxLines)
            throw new LedgerRuleException("lines", $"Use at most {MaxLines} lines");

        var alreadyUsed = Lines.Select(l => l.CategoryId).ToHashSet();
        foreach (var line in lines)
        {
            Money.Cents(line.Amount, "lines");
            if (line.CategoryId is null && IsSynced)
                continue;
            if (line.CategoryId is not { } id || !categories.TryGetValue(id, out var category))
                throw new LedgerRuleException("lines", "Pick a category for every line");
            if (category.IsBuiltIn)
                throw new LedgerRuleException("lines", "Transfers and opening balances are made their own way, not picked as a category");
            if (category.IsArchived && !alreadyUsed.Contains(line.CategoryId))
                throw new LedgerRuleException("lines", "Pick an active category");
        }
        if (lines.Sum(l => l.Amount) != amount)
            throw new LedgerRuleException("lines", "The lines must add up to the amount");
    }

    // Existing lines are updated in place so the change log shows what changed; extra ones are added, leftover ones removed
    private void SetLines(IReadOnlyList<LineInput> lines, DateTimeOffset now)
    {
        var current = Lines.ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = i < current.Count ? current[i] : AddLine();
            line.Set(lines[i].CategoryId, lines[i].Amount);
            // A new part starts with the first part's tags; otherwise leaving them out keeps them
            if ((lines[i].TagIds ?? (i < current.Count ? null : Lines.First().TagIds)) is { } tagIds)
                line.SetTags(tagIds);
        }
        foreach (var leftover in current.Skip(lines.Count))
            leftover.DeletedAt = now;
    }

    // Only a transfer's side is made this way, and a transfer has no tags
    private void SetSingleLine(Guid categoryId)
    {
        var line = Lines.SingleOrDefault() ?? AddLine();
        line.Set(categoryId, Amount);
        line.SetTags([]);
    }

    private TransactionLine AddLine()
    {
        var line = new TransactionLine(Id, _lines.Count == 0 ? 0 : _lines.Max(l => l.Position) + 1);
        _lines.Add(line);
        return line;
    }

    private static string? CleanNotes(string? notes)
    {
        var cleaned = notes?.Trim();
        if (string.IsNullOrEmpty(cleaned))
            return null;
        if (cleaned.Length > MaxNotesLength)
            throw new LedgerRuleException("notes", $"Use at most {MaxNotesLength} characters");
        return cleaned;
    }

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyPattern();
}
