namespace FinanceTracker.Api.Modules.Ledger.Domain;

public sealed partial class Transaction
{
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
}

/// <summary>A place in the day order: just before one transaction, just after one, or at the end of a day</summary>
public sealed record MovePlace(Guid? BeforeId, Guid? AfterId, DateOnly Date);
