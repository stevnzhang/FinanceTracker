using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.Inbox;

internal static class WaitingAgain
{
    /// <summary>Entries that wait in the Inbox again because a transfer was undone are plain imports again: a bank record merged into one goes back to Added with its own date</summary>
    public static async Task PutBackRecordsAsync(AppDbContext db, LedgerInbox ledger, IReadOnlyCollection<Guid> transactionIds, CancellationToken ct)
    {
        if (transactionIds.Count == 0)
            return;

        var records = await db.Set<ImportRecord>()
            .Where(r => r.Outcome == ImportOutcome.Merged && r.TransactionId != null && transactionIds.Contains(r.TransactionId.Value))
            .Where(r => db.Set<ImportBatch>().Any(b => b.Id == r.BatchId && b.UndoneAt == null))
            .ToListAsync(ct);
        foreach (var record in records)
        {
            record.Outcome = ImportOutcome.Added;
            record.PreviousDate = null;
            record.PreviousAmount = null;
            record.WaitingTransactionId = null;
        }
        await ledger.RedateWaitingAsync(records.ToDictionary(r => r.TransactionId!.Value, r => r.Date), ct);
    }
}
