using System.Text.RegularExpressions;
using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>One line as entered; a transaction you enter always has a category, only imports waiting for review may have none</summary>
public sealed record LineInput(Guid CategoryId, decimal Amount);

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

    /// <summary>A line from a bank file: waiting for review, with one line that has no category and no payee</summary>
    public static Transaction CreateImported(Guid id, Account account, DateOnly date, decimal amount, int nextDayOrder)
    {
        var cents = Money.Cents(amount, "amount");
        var transaction = new Transaction { Id = id, IsWaiting = true, FromBank = true };
        transaction.Place(account, date, nextDayOrder);
        transaction.Amount = cents;
        transaction.AddLine().Set(null, cents);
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

        ApplyCategorized(details, categories, nextDayOrder, now);
    }

    /// <summary>Reviewing an import: it gets its payee and category and counts from now on, keeping its date, amount and place in the day</summary>
    public void Confirm(Payee payee, Category category)
    {
        if (!IsWaiting)
            throw new LedgerRuleException("id", "That transaction isn't waiting for review");
        if (payee.IsArchived)
            throw new LedgerRuleException("payeeName", "Pick an active payee");
        if (category.IsBuiltIn || category.IsArchived)
            throw new LedgerRuleException("categoryId", "Pick an active income or spending category");

        PayeeId = payee.Id;
        Lines.Single().Set(category.Id, Amount);
        IsWaiting = false;
    }

    /// <summary>Undoes a review: back to waiting with no payee and no category, unless it was split or made a transfer since</summary>
    public void Unconfirm()
    {
        if (IsWaiting)
            return;
        if (IsTransfer)
            throw new LedgerRuleException("id", "That transaction was turned into a transfer");
        if (Lines.Count() != 1)
            throw new LedgerRuleException("id", "That transaction was split since");

        PayeeId = null;
        Lines.Single().Set(null, Amount);
        IsWaiting = true;
    }

    /// <summary>Reviewing an import as one side of a transfer with another of your accounts: no payee, the Transfer category, its date, amount and place in the day kept</summary>
    public void ConfirmAsTransfer(Account own, Account other, Guid groupId, Category transfer)
    {
        if (!IsWaiting)
            throw new LedgerRuleException("id", "That transaction isn't waiting for review");
        CheckCurrentAccount(own);
        if (transfer.Role != CategoryRole.Transfer)
            throw new InvalidOperationException("A transfer uses the built-in Transfer category");
        if (other.Id == own.Id)
            throw new LedgerRuleException("transferAccountId", "Pick another account");
        if (other.ArchivedAt is not null)
            throw new LedgerRuleException("transferAccountId", "This account is archived; restore it first");

        TransferGroupId = groupId;
        TransferAccountId = other.Id;
        PayeeId = null;
        Lines.Single().Set(transfer.Id, Amount);
        IsWaiting = false;
    }

    /// <summary>Undoes a review as a transfer: back to waiting, no longer a transfer, with no payee and no category</summary>
    public void UnconfirmTransfer()
    {
        if (IsWaiting)
            return;
        if (!IsTransfer)
            throw new LedgerRuleException("id", "That transaction is no longer a transfer");
        if (Lines.Count() != 1)
            throw new LedgerRuleException("id", "That transaction was split since");

        TransferGroupId = null;
        TransferAccountId = null;
        PayeeId = null;
        Lines.Single().Set(null, Amount);
        IsWaiting = true;
    }

    /// <summary>A waiting import takes another date, going to the end of that day</summary>
    public void RedateWaiting(Account account, DateOnly date, int nextDayOrder)
    {
        if (!IsWaiting)
            throw new LedgerRuleException("id", "That transaction isn't waiting for review");
        CheckCurrentAccount(account);
        Place(account, date, nextDayOrder);
    }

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

    public bool IsOpeningBalance(IReadOnlyDictionary<Guid, Category> categories) =>
        Lines.Any(l => l.CategoryId is { } id && categories.TryGetValue(id, out var category) && category.Role == CategoryRole.OpeningBalance);

    /// <summary>Your own entry that no bank record has matched yet: live, not waiting, not an opening balance</summary>
    public bool IsProvisional(IReadOnlyDictionary<Guid, Category> categories) =>
        DeletedAt is null && !IsWaiting && !FromBank && !IsOpeningBalance(categories);

    /// <summary>Why a bank record with this amount can't merge into the entry, or null when it can</summary>
    public string? WhyNotMerge(IReadOnlyDictionary<Guid, Category> categories, decimal amount)
    {
        if (!IsProvisional(categories))
            return "That entry can't take a bank record";
        if (amount != Amount && (IsTransfer || Lines.Count() != 1))
            return "That entry's amount can't change";
        return null;
    }

    /// <summary>
    /// A bank record merges into the entry: the bank's date and amount win, except that a transfer keeps its date;
    /// everything else stays as you entered it. Returns the date and amount it had
    /// </summary>
    public (DateOnly Date, decimal Amount) MergeBankRecord(
        Account account, IReadOnlyDictionary<Guid, Category> categories, DateOnly date, decimal amount, int nextDayOrder)
    {
        CheckCurrentAccount(account);
        var cents = Money.Cents(amount, "amount");
        if (WhyNotMerge(categories, cents) is { } why)
            throw new LedgerRuleException("entryId", why);

        var previous = (Date, Amount);
        TakeBankValues(account, IsTransfer ? Date : date, cents, nextDayOrder);
        FromBank = true;
        return previous;
    }

    /// <summary>Puts the entry back as it was before a bank record merged into it; an amount changed to a split or transfer since stays</summary>
    public void UndoMergeBankRecord(Account account, DateOnly date, decimal amount, int nextDayOrder)
    {
        CheckCurrentAccount(account);
        if (!FromBank)
            return;
        TakeBankValues(account, IsTransfer ? Date : date, !IsTransfer && Lines.Count() == 1 ? amount : Amount, nextDayOrder);
        FromBank = false;
    }

    private void TakeBankValues(Account account, DateOnly date, decimal amount, int nextDayOrder)
    {
        if (date != Date)
            Place(account, date, nextDayOrder);
        if (amount == Amount)
            return;
        var line = Lines.Single();
        Amount = amount;
        line.Set(line.CategoryId, amount);
    }

    internal static Transaction NewTransferLeg(Guid groupId) => new() { Id = Guid.CreateVersion7(), TransferGroupId = groupId };

    internal void SetTransferLeg(Account account, Account other, DateOnly date, decimal amount, string? notes, Category transfer, int nextDayOrder)
    {
        if (transfer.Role != CategoryRole.Transfer)
            throw new InvalidOperationException("A transfer uses the built-in Transfer category");

        Place(account, date, nextDayOrder);
        TransferAccountId = other.Id;
        Amount = amount;
        Notes = CleanNotes(notes);
        SetSingleLine(transfer.Id);
    }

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

    /// <summary>Puts restored transactions back where they were in their day: before the first one that came after them</summary>
    public static void PutBack(IReadOnlyCollection<Transaction> day, IReadOnlyList<Transaction> restored)
    {
        var moving = restored.OrderBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ToList();
        var first = moving[0];
        var next = day
            .Where(t => t.Date == first.Date && !restored.Contains(t))
            .Where(t => t.DayOrder > first.DayOrder || (t.DayOrder == first.DayOrder && t.CreatedAt > first.CreatedAt))
            .OrderBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .FirstOrDefault();
        Move(day, moving, first.Date, next?.Id, null);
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

    /// <summary>Used when its payee is merged into another</summary>
    public void MoveToPayee(Payee into) => PayeeId = into.Id;

    /// <summary>
    /// A drag and drop: puts the moving transactions (a transfer's two sides move as one) just before or just after another
    /// transaction on the day, or at its end when neither is given; the rest of the day keeps its order
    /// </summary>
    public static void Move(IReadOnlyCollection<Transaction> day, IReadOnlyList<Transaction> moving, DateOnly date, Guid? beforeId, Guid? afterId)
    {
        if (beforeId is not null && afterId is not null)
            throw new LedgerRuleException("beforeId", "Send the transaction to go before or the one to go after, not both");
        var field = afterId is null ? "beforeId" : "afterId";
        var targetId = beforeId ?? afterId;
        if (targetId is { } id && moving.Any(m => m.Id == id))
            throw new LedgerRuleException(field, "Pick a different transaction");

        var ordered = day.Where(t => t.Date == date && !moving.Contains(t)).OrderBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ToList();
        var at = ordered.Count;
        if (targetId is { } target)
        {
            var next = ordered.SingleOrDefault(t => t.Id == target)
                ?? throw new LedgerRuleException(field, "That transaction isn't on that day");
            // A transfer's two sides stay together, so a drop next to one goes before or after both
            var pair = next.TransferGroupId is { } group ? ordered.FindAll(t => t.TransferGroupId == group) : [next];
            at = afterId is null ? ordered.IndexOf(pair[0]) : ordered.IndexOf(pair[^1]) + 1;
        }
        ordered.InsertRange(at, moving);
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].DayOrder = i;
    }

    /// <summary>Where the moving transactions sit now, as the move that puts them back: before the one after them, else after the one before, else just their day</summary>
    public static MovePlace PlaceOf(IReadOnlyCollection<Transaction> day, IReadOnlyList<Transaction> moving)
    {
        var first = moving[0];
        var ordered = day.Where(t => t.Date == first.Date).OrderBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ToList();
        var at = ordered.IndexOf(first);
        var next = ordered.Skip(at + 1).FirstOrDefault(t => !moving.Contains(t) && !t.IsWaiting);
        var previous = ordered.Take(at).LastOrDefault(t => !moving.Contains(t) && !t.IsWaiting);
        return next is not null ? new(next.Id, null, first.Date) : new(null, previous?.Id, first.Date);
    }

    /// <summary>A drag to another day changes the date; an opening balance or adjustment keeps its own, as does anything in an archived account</summary>
    public void MoveToDate(Account account, IReadOnlyDictionary<Guid, Category> categories, DateOnly date)
    {
        if (date == Date)
            return;
        CheckCurrentAccount(account);
        if (Lines.Any(l => l.CategoryId is { } id && categories.TryGetValue(id, out var c) && c.Role is CategoryRole.OpeningBalance or CategoryRole.BalanceAdjustment))
            throw new LedgerRuleException("id", "Opening balances and adjustments keep their date");
        Date = date;
    }

    // One order per day across all accounts; a transaction keeps its place unless it moves to another date, where it goes to the end
    private void Place(Account account, DateOnly date, int nextDayOrder)
    {
        if (account.TrackedBy != TrackedBy.Transactions)
            throw new LedgerRuleException("accountId", "This account is tracked by its balance, so it has no transactions");
        if (account.ArchivedAt is not null)
            throw new LedgerRuleException("accountId", "This account is archived; restore it first");

        if (AccountId == Guid.Empty || date != Date)
            DayOrder = nextDayOrder;
        AccountId = account.Id;
        Date = date;
    }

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
            if (!categories.TryGetValue(line.CategoryId, out var category))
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
        }
        foreach (var leftover in current.Skip(lines.Count))
            leftover.DeletedAt = now;
    }

    private void SetSingleLine(Guid categoryId) => (Lines.SingleOrDefault() ?? AddLine()).Set(categoryId, Amount);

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

/// <summary>A place in the day order: just before one transaction, just after one, or at the end of a day</summary>
public sealed record MovePlace(Guid? BeforeId, Guid? AfterId, DateOnly Date);
