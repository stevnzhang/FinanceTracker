namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>
/// A move between two of your own accounts as entered: a positive amount from one account to the other.
/// Without a date each existing side keeps its own, since two banks can post one transfer on different days
/// </summary>
public sealed record TransferDetails(Account From, Account To, DateOnly? FromDate, DateOnly? ToDate, decimal Amount, string? Notes);

/// <summary>A transfer is a leg in each account tracked by transactions, sharing one group id; it is never income or spending</summary>
public static class Transfer
{
    /// <summary>Creates or updates the legs of one transfer and returns the legs that are new; legAccounts holds each existing leg's account</summary>
    public static List<Transaction> Apply(
        Guid groupId, IReadOnlyList<Transaction> legs, IReadOnlyDictionary<Guid, Account> legAccounts, TransferDetails details,
        Category transferCategory, int nextDayOrder, DateTimeOffset now)
    {
        foreach (var existing in legs)
            existing.CheckCurrentAccount(legAccounts[existing.AccountId]);
        var (from, to) = (details.From, details.To);
        if (from.Id == to.Id)
            throw new LedgerRuleException("toAccountId", "Pick two different accounts");
        if (from.TrackedBy != TrackedBy.Transactions && to.TrackedBy != TrackedBy.Transactions)
            throw new LedgerRuleException("fromAccountId", "At least one of the accounts must be tracked by transactions");
        if (from.ArchivedAt is not null)
            throw new LedgerRuleException("fromAccountId", "This account is archived; restore it first");
        if (to.ArchivedAt is not null)
            throw new LedgerRuleException("toAccountId", "This account is archived; restore it first");
        var amount = Money.Cents(details.Amount, "amount");
        if (amount <= 0)
            throw new LedgerRuleException("amount", "Enter an amount above zero");

        var added = new List<Transaction>();
        var (outgoing, incoming) = (legs.SingleOrDefault(l => l.Amount < 0), legs.SingleOrDefault(l => l.Amount > 0));
        var fromDate = details.FromDate ?? (outgoing ?? incoming)?.Date ?? throw new LedgerRuleException("date", "Enter a date");
        var toDate = details.ToDate ?? (incoming ?? outgoing)?.Date ?? fromDate;
        SetLeg(outgoing, from, to, fromDate, -amount, nextDayOrder);
        SetLeg(incoming, to, from, toDate, amount, nextDayOrder + 1);
        return added;

        // An account tracked by its balance has no leg; only the tracked side is recorded
        void SetLeg(Transaction? leg, Account account, Account other, DateOnly date, decimal signedAmount, int dayOrder)
        {
            if (account.TrackedBy != TrackedBy.Transactions)
            {
                leg?.Remove(now);
                return;
            }
            if (leg is null)
            {
                leg = Transaction.NewTransferLeg(groupId);
                added.Add(leg);
            }
            leg.SetTransferLeg(account, other, date, signedAmount, details.Notes, transferCategory, dayOrder);
        }
    }
}
