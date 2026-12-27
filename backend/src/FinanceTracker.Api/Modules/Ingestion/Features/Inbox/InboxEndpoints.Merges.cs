using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.Inbox;

public static partial class InboxEndpoints
{
    /// <summary>Merges a waiting import into one of your entries it may be; the receipt is needed to undo it</summary>
    private static async Task<Results<Ok<MergeResponse>, NotFound, ValidationProblem>> Merge(
        Guid transactionId, MergeRequest request, AppDbContext db, LedgerInbox inbox, LedgerImports imports, LedgerMerges merges,
        MergeFinder finder, TimeProvider clock, CancellationToken ct)
    {
        if (await LiveRecords(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        if (record.Outcome != ImportOutcome.Added || record.KeptSeparate || !await IsWaitingAsync(inbox, transactionId, ct))
            return Problem("transactionId", "That transaction can't be merged");
        if ((await CandidatesAsync(db, inbox, finder, record, ct)).All(e => e.Id != request?.EntryId))
            return Problem("entryId", "That isn't one of your entries this can merge with");

        var now = Truncated(clock.GetUtcNow());
        var receipt = await merges.MergeAsync(request!.EntryId, record.Date, record.Amount, Descriptions.LearnedName(record.CleanedDescription), ct,
            record.ExternalId is not null);
        await imports.RemoveImportedAsync([transactionId], now, ct);
        record.Outcome = ImportOutcome.Merged;
        record.TransactionId = receipt.EntryId;
        record.PreviousDate = receipt.PreviousDate;
        record.PreviousAmount = receipt.PreviousAmount;
        record.WaitingTransactionId = transactionId;
        await db.SaveChangesAsync(ct);

        var name = receipt.BankNameChange is { } c ? new BankNameChangeDto(c.Name, c.PayeeId, c.PreviousPayeeId) : null;
        return TypedResults.Ok(new MergeResponse(receipt.EntryId, transactionId, now, receipt.PreviousDate, receipt.PreviousAmount, name));
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> UndoMerge(
        Guid transactionId, MergeResponse receipt, AppDbContext db, LedgerImports imports, LedgerMerges merges, TimeProvider clock, CancellationToken ct)
    {
        if (await LiveRecords(db).SingleOrDefaultAsync(r => r.WaitingTransactionId == transactionId && r.Outcome == ImportOutcome.Merged, ct)
            is not { } record)
            return TypedResults.NotFound();
        if (receipt.EntryId != record.TransactionId)
            return Problem("entryId", "That isn't the entry this was merged into");

        var change = receipt.BankNameChange is { } c ? new BankNameChange(c.Name, c.PayeeId, c.PreviousPayeeId) : null;
        await merges.UnmergeAsync(new MergeReceipt(receipt.EntryId, receipt.PreviousDate, receipt.PreviousAmount, change), true, clock.GetUtcNow(), ct);
        await imports.RestoreImportedAsync([transactionId], receipt.RemovedAt, ct);
        record.Outcome = ImportOutcome.Added;
        record.TransactionId = transactionId;
        record.PreviousDate = null;
        record.PreviousAmount = null;
        record.WaitingTransactionId = null;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Keep both: a waiting import that matches your entries is no longer offered a merge</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> Separate(
        Guid transactionId, AppDbContext db, LedgerInbox inbox, MergeFinder finder, CancellationToken ct)
    {
        if (await LiveRecords(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        if (record.Outcome != ImportOutcome.Added || record.KeptSeparate || !await IsWaitingAsync(inbox, transactionId, ct)
            || (await CandidatesAsync(db, inbox, finder, record, ct)).Count == 0)
            return Problem("transactionId", "That transaction has no entry of yours to merge with");

        record.KeptSeparate = true;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> UndoSeparate(Guid transactionId, AppDbContext db, CancellationToken ct)
    {
        if (await LiveRecords(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        if (!record.KeptSeparate)
            return Problem("transactionId", "That transaction wasn't kept separate");

        record.KeptSeparate = false;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Your entries one waiting import may be, worked out now</summary>
    private static async Task<IReadOnlyList<ProvisionalEntry>> CandidatesAsync(
        AppDbContext db, LedgerInbox inbox, MergeFinder finder, ImportRecord record, CancellationToken ct)
    {
        var accountId = await db.Set<ImportBatch>().Where(b => b.Id == record.BatchId).Select(b => b.AccountId).SingleAsync(ct);
        var suggestion = Matching.Suggest(record.CleanedDescription, record.BankCategory, await inbox.PayeesAsync(ct), await inbox.CategoriesAsync(ct),
            accountId, await inbox.ActiveAccountIdsAsync(ct), record.MerchantName);
        var found = await finder.FindAsync([new RowToMatch(record.Id, accountId, record.Date, record.Amount, suggestion.PayeeId)], ct);
        return found[record.Id];
    }
}
