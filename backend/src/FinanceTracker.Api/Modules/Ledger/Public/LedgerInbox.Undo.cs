using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

public sealed partial class LedgerInbox
{
    /// <summary>
    /// Puts a review back as it was; does nothing if none of its transactions is still reviewed. Returns the ids of entries made
    /// for a transfer that took a bank record since and so wait in the Inbox again, for the caller to put that record back
    /// </summary>
    public async Task<IReadOnlyList<Guid>> UndoConfirmAsync(ConfirmReceipt receipt, DateTimeOffset now, CancellationToken ct)
    {
        var wanted = receipt.TransactionIds.Concat(receipt.Transfers.Where(t => t.OtherTransactionId != null).Select(t => t.OtherTransactionId!.Value)).ToList();
        var transactions = (await db.Set<Transaction>().Include(t => t.AllLines).Where(t => wanted.Contains(t.Id)).ToListAsync(ct))
            .ToDictionary(t => t.Id);
        var reviewed = receipt.TransactionIds.Select(transactions.GetValueOrDefault).OfType<Transaction>().Where(t => !t.NeedsReview).ToList();
        if (reviewed.Count == 0)
            return [];

        // A review with no other side may have one now, added when that account started being tracked, so it goes as a created one
        var oneSided = receipt.Transfers.Where(t => t.OtherTransactionId == null).Select(t => t.TransactionId).ToHashSet();
        var groups = reviewed.Where(t => oneSided.Contains(t.Id) && t.IsTransfer).Select(t => t.TransferGroupId!.Value).ToList();
        var since = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => t.TransferGroupId != null && groups.Contains(t.TransferGroupId.Value) && !wanted.Contains(t.Id)).ToListAsync(ct);
        foreach (var side in since)
            transactions[side.Id] = side;
        var reviewedSides = receipt.Transfers.Select(t =>
            t.OtherTransactionId is null && since.Find(s => s.TransferGroupId == transactions.GetValueOrDefault(t.TransactionId)?.TransferGroupId) is { } side
                ? t with { OtherTransactionId = side.Id, Created = true }
                : t).ToList();
        await LedgerQueries.RefuseArchivedAsync(db, transactions.Values, ct);

        var takenBack = new List<Guid>();
        foreach (var transfer in reviewedSides)
        {
            if (!transactions.TryGetValue(transfer.TransactionId, out var own) || own.IsWaiting || !own.IsTransfer)
                continue;
            var group = own.TransferGroupId;
            own.UnconfirmTransfer();
            if (transfer.OtherTransactionId is not { } otherId || !transactions.TryGetValue(otherId, out var other)
                || other.IsWaiting || other.TransferGroupId != group)
                continue;

            // A side made for the transfer goes unless a bank record has merged into it; one that was an import goes back to waiting
            if (transfer.Created && !other.FromBank)
                other.Remove(now);
            else
            {
                other.UnconfirmTransfer();
                // A note the review copied from the first side goes with it
                if (other.Notes == own.Notes)
                    other.SetReviewNotes(null);
                if (transfer.Created)
                    takenBack.Add(other.Id);
            }
        }
        foreach (var transaction in reviewed.Where(t => !t.NeedsReview))
            transaction.Unconfirm();

        var payeeIds = receipt.UsualChanges.Select(c => c.PayeeId).Concat(receipt.CreatedPayeeIds).ToList();
        var payees = await db.Set<Payee>().Where(p => payeeIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var change in receipt.UsualChanges.AsEnumerable().Reverse())
            if (payees.TryGetValue(change.PayeeId, out var payee))
                payee.RestoreUsual(change.PreviousCategoryId, change.PreviousTransferAccountId);

        var names = receipt.BankNameChanges.Select(c => c.Name).Distinct().ToList();
        var saved = await db.Set<PayeeBankName>().Where(b => names.Contains(b.Name)).ToDictionaryAsync(b => b.Name, ct);
        foreach (var change in receipt.BankNameChanges.AsEnumerable().Reverse())
        {
            if (!saved.TryGetValue(change.Name, out var row) || row.PayeeId != change.PayeeId)
                continue;
            if (change.PreviousPayeeId is { } previous)
                row.PayeeId = previous;
            else
                row.DeletedAt ??= now;
        }

        // A payee someone has used since stays
        var used = await db.Set<Transaction>().Where(t => t.PayeeId != null && receipt.CreatedPayeeIds.Contains(t.PayeeId.Value))
            .Where(t => !receipt.TransactionIds.Contains(t.Id)).Select(t => t.PayeeId!.Value).Distinct().ToListAsync(ct);
        foreach (var id in receipt.CreatedPayeeIds.Except(used))
            if (payees.TryGetValue(id, out var payee))
                payee.DeletedAt ??= now;
        return takenBack;
    }

    /// <summary>
    /// Takes the imports that were confirmed as transfers out of their transfers before they are removed: each goes back to waiting
    /// and its other side is removed, or goes back to waiting if a bank record is part of it. Returns the ids put back to waiting
    /// </summary>
    public async Task<IReadOnlyList<Guid>> ReleaseTransfersAsync(IReadOnlyCollection<Guid> transactionIds, DateTimeOffset now, CancellationToken ct)
    {
        var own = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => transactionIds.Contains(t.Id) && t.TransferGroupId != null && !t.IsWaiting).ToListAsync(ct);
        if (own.Count == 0)
            return [];

        var groups = own.Select(t => t.TransferGroupId!.Value).Distinct().ToList();
        var legs = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => t.TransferGroupId != null && groups.Contains(t.TransferGroupId.Value)).ToListAsync(ct);
        await LedgerQueries.RefuseArchivedAsync(db, legs, ct);
        var waiting = new List<Guid>();
        foreach (var transaction in own.Where(t => t.IsTransfer))
        {
            foreach (var other in legs.Where(l => l.Id != transaction.Id && l.TransferGroupId == transaction.TransferGroupId).ToList())
            {
                if (!other.FromBank)
                {
                    other.Remove(now);
                    continue;
                }
                other.UnconfirmTransfer();
                waiting.Add(other.Id);
            }
            transaction.UnconfirmTransfer();
        }
        return waiting;
    }

    /// <summary>Gives waiting imports the date their bank record had, going to the end of that day; one with that date already is left alone</summary>
    public async Task RedateWaitingAsync(IReadOnlyDictionary<Guid, DateOnly> dates, CancellationToken ct)
    {
        var ids = dates.Keys.ToList();
        // Ones put back to waiting in this change are not waiting in the database yet
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, ct);
        foreach (var transaction in transactions.Where(t => t.IsWaiting && t.Date != dates[t.Id]))
            transaction.RedateWaiting(accounts[transaction.AccountId], dates[transaction.Id], await LedgerQueries.NextDayOrderWithPendingAsync(db, dates[transaction.Id]));
    }
}
