using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.Inbox;

public static partial class InboxEndpoints
{
    /// <summary>A possible duplicate the user says is real: it is no longer flagged</summary>
    private static Task<Results<NoContent, NotFound, ValidationProblem>> Keep(Guid transactionId, AppDbContext db, LedgerInbox ledger, CancellationToken ct) =>
        Switch(transactionId, db, ledger, ImportOutcome.PossibleDuplicate, ImportOutcome.Added, ct);

    private static Task<Results<NoContent, NotFound, ValidationProblem>> UndoKeep(Guid transactionId, AppDbContext db, LedgerInbox ledger, CancellationToken ct) =>
        Switch(transactionId, db, ledger, ImportOutcome.Added, ImportOutcome.PossibleDuplicate, ct);

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> Switch(
        Guid transactionId, AppDbContext db, LedgerInbox ledger, ImportOutcome from, ImportOutcome to, CancellationToken ct)
    {
        if (await LiveRecords(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        if (record.DuplicateOfRecordId is null || record.Outcome != from)
            return Problem("transactionId", "That transaction isn't a possible duplicate");
        if (!await IsWaitingAsync(ledger, transactionId, ct))
            return Problem("transactionId", "That transaction isn't waiting for review");

        record.Outcome = to;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Deletes a possible duplicate the user says is not real; the time returned is needed to put it back</summary>
    private static async Task<Results<Ok<RemoveResponse>, NotFound, ValidationProblem>> Remove(
        Guid transactionId, AppDbContext db, LedgerInbox inbox, LedgerImports ledger, TimeProvider clock, CancellationToken ct)
    {
        if (await LiveRecords(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        if (record.Outcome != ImportOutcome.PossibleDuplicate)
            return Problem("transactionId", "That transaction isn't a possible duplicate");
        if (!await IsWaitingAsync(inbox, transactionId, ct))
            return Problem("transactionId", "That transaction isn't waiting for review");

        var now = Truncated(clock.GetUtcNow());
        await ledger.RemoveImportedAsync([transactionId], now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new RemoveResponse(now));
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> UndoRemove(
        Guid transactionId, RestoreRequest request, AppDbContext db, LedgerImports ledger, CancellationToken ct)
    {
        if (await LiveRecords(db).AnyAsync(r => r.TransactionId == transactionId, ct) is false)
            return TypedResults.NotFound();

        await ledger.RestoreImportedAsync([transactionId], request.RemovedAt, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
