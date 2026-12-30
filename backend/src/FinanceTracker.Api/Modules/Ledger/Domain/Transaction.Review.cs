namespace FinanceTracker.Api.Modules.Ledger.Domain;

public sealed partial class Transaction
{
    /// <summary>A line from a bank file: waiting for review, with one line that has no category and no payee</summary>
    public static Transaction CreateImported(Guid id, Account account, DateOnly date, decimal amount, int nextDayOrder, string? bankName = null)
    {
        var cents = Money.Cents(amount, "amount");
        var transaction = new Transaction { Id = id, IsWaiting = true, FromBank = true, BankName = bankName, Review = ReviewStatus.Unreviewed };
        transaction.Place(account, date, nextDayOrder);
        transaction.Amount = cents;
        transaction.AddLine().Set(null, cents);
        return transaction;
    }

    /// <summary>Notes whether the bank has posted it; nothing else changes</summary>
    public void SetPending(bool pending) => IsPending = pending;

    /// <summary>Notes whether you have looked at it; nothing else changes</summary>
    public void Mark(ReviewStatus status) => Review = status;

    /// <summary>Reviewing an import: it gets its payee and category and counts from now on, keeping its date, amount and place in the day</summary>
    public void Confirm(Payee payee, Category category)
    {
        if (!NeedsReview)
            throw new LedgerRuleException("id", "That transaction isn't waiting for review");
        if (payee.IsArchived)
            throw new LedgerRuleException("payeeName", "Pick an active payee");
        if (category.IsBuiltIn || category.IsArchived)
            throw new LedgerRuleException("categoryId", "Pick an active income or spending category");

        PayeeId = payee.Id;
        Lines.Single().Set(category.Id, Amount);
        IsWaiting = false;
    }

    /// <summary>A synced charge whose category isn't known counts as Uncategorized and stays in the Inbox</summary>
    public void CountUncategorized(Payee payee)
    {
        PayeeId = payee.Id;
        IsWaiting = false;
    }

    /// <summary>Forgets what the app filed it as, the tags of its rules included, so it is filed again as if it had just come from the bank</summary>
    internal void ArriveAgain(IReadOnlyList<Guid> ruleTags)
    {
        PayeeId = null;
        var line = Lines.Single();
        line.Set(null, Amount);
        line.SetTags(line.TagIds.Except(ruleTags));
        Ignored = IgnoredFrom.None;
        IsWaiting = true;
    }

    /// <summary>The note typed while reviewing; undoing the review leaves it on the waiting import, whose row shows it</summary>
    public void SetReviewNotes(string? notes) => Notes = CleanNotes(notes);

    /// <summary>Undoes a review: back to the Inbox with no payee and no category, unless it was split or made a transfer since; a synced charge still counts</summary>
    public void Unconfirm()
    {
        if (NeedsReview)
            return;
        if (IsTransfer)
            throw new LedgerRuleException("id", "That transaction was turned into a transfer");
        if (Lines.Count() != 1)
            throw new LedgerRuleException("id", "That transaction was split since");

        PayeeId = null;
        Lines.Single().Set(null, Amount);
        IsWaiting = !IsSynced;
        // Only a rule can have ignored or tagged an import that goes back to waiting
        if (IsWaiting)
        {
            Ignored = IgnoredFrom.None;
            Lines.Single().SetTags([]);
        }
        Review = ReviewStatus.Unreviewed;
    }

    /// <summary>Reviewing an import as one side of a transfer with another of your accounts: no payee, the Transfer category, its date, amount and place in the day kept</summary>
    public void ConfirmAsTransfer(Account own, Account other, Guid groupId, Category transfer)
    {
        if (!NeedsReview)
            throw new LedgerRuleException("id", "That transaction isn't waiting for review");
        JoinTransfer(own, other, groupId, transfer);
    }

    /// <summary>The same for a side that was found rather than reviewed, which may already count as a one-sided transfer</summary>
    internal void JoinTransfer(Account own, Account other, Guid groupId, Category transfer)
    {
        if (IsTransfer || (!NeedsReview && !IsSynced))
            throw new LedgerRuleException("id", "That transaction can't be part of this transfer");
        CheckCurrentAccount(own);
        if (transfer.Role != CategoryRole.Transfer)
            throw new InvalidOperationException("A transfer uses the built-in Transfer category");
        if (other.Id == own.Id)
            throw new LedgerRuleException("transferAccountId", "Pick another account");
        if (other.ArchivedAt is not null)
            throw new LedgerRuleException("transferAccountId", "This account is archived; restore it first");

        TransferGroupId = groupId;
        TransferAccountId = other.Id;
        Ignored = IgnoredFrom.None;
        PayeeId = null;
        Lines.Single().Set(transfer.Id, Amount);
        Lines.Single().SetTags([]);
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
        Review = ReviewStatus.Unreviewed;
    }

    /// <summary>A waiting import takes another date, going to the end of that day</summary>
    public void RedateWaiting(Account account, DateOnly date, int nextDayOrder)
    {
        if (!IsWaiting)
            throw new LedgerRuleException("id", "That transaction isn't waiting for review");
        CheckCurrentAccount(account);
        Place(account, date, nextDayOrder);
    }

    /// <summary>Your own entry that no bank record has matched yet: live, not waiting, not an opening balance or adjustment, which no bank sends</summary>
    public bool IsProvisional(IReadOnlyDictionary<Guid, Category> categories) =>
        DeletedAt is null && !IsWaiting && !FromBank && !IsBalanceEntry(categories);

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
    /// everything else stays as you entered it. A synced record brings its bank name. Returns the date and amount it had
    /// </summary>
    public (DateOnly Date, decimal Amount) MergeBankRecord(
        Account account, IReadOnlyDictionary<Guid, Category> categories, DateOnly date, decimal amount, int nextDayOrder, string? bankName = null)
    {
        CheckCurrentAccount(account);
        var cents = Money.Cents(amount, "amount");
        if (WhyNotMerge(categories, cents) is { } why)
            throw new LedgerRuleException("entryId", why);

        var previous = (Date, Amount);
        TakeBankValues(account, IsTransfer ? Date : date, cents, nextDayOrder);
        FromBank = true;
        BankName = bankName;
        // Its own bank record says from now on whether it is pending
        IsPending = false;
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
        BankName = null;
        IsPending = false;
    }

    /// <summary>The bank changed a posted record: its date and amount win, but a transfer keeps its date; false when the amount can't change because it is split or a transfer</summary>
    public bool TakeBankChange(Account account, DateOnly date, decimal amount, int nextDayOrder)
    {
        var cents = Money.Cents(amount, "amount");
        var fits = cents == Amount || (!IsTransfer && Lines.Count() == 1);
        TakeBankValues(account, IsTransfer ? Date : date, fits ? cents : Amount, nextDayOrder);
        return fits;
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
}
