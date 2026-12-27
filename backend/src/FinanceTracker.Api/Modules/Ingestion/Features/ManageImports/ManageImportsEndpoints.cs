using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.ManageImports;

/// <summary>An imported file; Added counts the transactions it brought in</summary>
public sealed record ImportBatchResponse(Guid Id, string FileName, DateTimeOffset ImportedAt, int Added);

public static class ManageImportsEndpoints
{
    public static void MapManageImportsEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/accounts/{accountId:guid}/imports", ListImports).WithName("ListAccountImports").WithTags("Imports");
        api.MapPost("/imports/{id:guid}/undo", UndoImport).WithName("UndoImport").WithTags("Imports");
        api.MapPost("/imports/{id:guid}/restore", RestoreImport).WithName("RestoreImport").WithTags("Imports");
    }

    /// <summary>Files imported into the account and not undone, newest first</summary>
    private static async Task<Ok<List<ImportBatchResponse>>> ListImports(Guid accountId, AppDbContext db, CancellationToken ct)
    {
        var batches = await db.Set<ImportBatch>().Where(b => b.AccountId == accountId && b.UndoneAt == null)
            .OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
            .ToListAsync(ct);
        var ids = batches.Select(b => b.Id).ToList();
        var added = await db.Set<ImportRecord>()
            .Where(r => ids.Contains(r.BatchId) && r.Outcome != ImportOutcome.AlreadyImported && r.Outcome != ImportOutcome.Merged)
            .GroupBy(r => r.BatchId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return TypedResults.Ok(batches.Select(b => new ImportBatchResponse(b.Id, b.FileName, b.CreatedAt, added.GetValueOrDefault(b.Id))).ToList());
    }

    /// <summary>Removes every transaction the file added; undoing a file already undone is refused</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> UndoImport(
        Guid id, AppDbContext db, LedgerImports ledger, LedgerMerges merges, LedgerInbox inbox, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Set<ImportBatch>().SingleOrDefaultAsync(b => b.Id == id, ct) is not { } batch)
            return TypedResults.NotFound();
        if (batch.UndoneAt is not null)
            return Problem("id", "That import was already undone");
        if (await ledger.FindTargetAsync(batch.AccountId, ct) is { IsArchived: true })
            return Problem("id", "This account is archived; restore it first");

        var now = clock.GetUtcNow();
        var records = await db.Set<ImportRecord>().Where(r => r.BatchId == id && r.TransactionId != null).ToListAsync(ct);
        foreach (var merged in records.Where(r => r.Outcome == ImportOutcome.Merged))
            await merges.UnmergeAsync(new MergeReceipt(merged.TransactionId!.Value, merged.PreviousDate!.Value, merged.PreviousAmount!.Value, null), false, now, ct);
        var added = records.Where(r => r.Outcome != ImportOutcome.Merged).Select(r => r.TransactionId!.Value).ToList();
        // A transfer made from a row is undone first, so its other side doesn't keep pointing at a removed one
        await WaitingAgain.PutBackRecordsAsync(db, inbox, await inbox.ReleaseTransfersAsync(added, now, ct), ct);
        await ledger.RemoveImportedAsync(added, now, ct);
        batch.UndoneAt = now;
        db.ChangeSource = $"Import:{id}";
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Brings an undone file back, unless its rows have been imported again since</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> RestoreImport(
        Guid id, AppDbContext db, LedgerImports ledger, LedgerMerges merges, CancellationToken ct)
    {
        if (await db.Set<ImportBatch>().SingleOrDefaultAsync(b => b.Id == id, ct) is not { } batch)
            return TypedResults.NotFound();
        if (batch.UndoneAt is not { } undoneAt)
            return Problem("id", "That import isn't undone");
        if (await ledger.FindTargetAsync(batch.AccountId, ct) is not { CanImport: true })
            return Problem("id", "That account can't take imports");

        var mine = await db.Set<ImportRecord>().Where(r => r.BatchId == id && r.Outcome != ImportOutcome.AlreadyImported).ToListAsync(ct);
        var dates = mine.Select(r => r.Date).Distinct().ToList();
        var later = await db.Set<ImportRecord>()
            .Where(r => r.Outcome != ImportOutcome.AlreadyImported && dates.Contains(r.Date))
            .Join(db.Set<ImportBatch>().Where(b => b.AccountId == batch.AccountId && b.UndoneAt == null && b.CreatedAt > batch.CreatedAt),
                r => r.BatchId, b => b.Id, (r, _) => new { r.Date, r.Amount, r.CleanedDescription })
            .ToListAsync(ct);
        var again = later.Select(r => (r.Date, r.Amount, r.CleanedDescription)).ToHashSet();
        if (mine.Any(r => again.Contains((r.Date, r.Amount, r.CleanedDescription))))
            return Problem("id", "These rows were imported again");

        await ledger.RestoreImportedAsync(
            mine.Where(r => r.TransactionId is not null && r.Outcome != ImportOutcome.Merged).Select(r => r.TransactionId!.Value).ToList(), undoneAt, ct);

        // A merged row merges again when its entry is still unmatched; otherwise it comes back as an import waiting in the Inbox
        foreach (var record in mine.Where(r => r.Outcome == ImportOutcome.Merged))
        {
            var receipt = await merges.TryMergeAsync(record.TransactionId!.Value, record.Date, record.Amount, Descriptions.LearnedName(record.CleanedDescription), ct,
                record.ExternalId is not null);
            if (receipt is not null)
            {
                record.PreviousDate = receipt.PreviousDate;
                record.PreviousAmount = receipt.PreviousAmount;
                continue;
            }

            var waiting = Guid.CreateVersion7();
            await ledger.AddWaitingAsync(batch.AccountId, [new ImportedLine(waiting, record.Date, record.Amount,
                record.ExternalId is null ? null : Descriptions.LearnedName(record.CleanedDescription))], ct);
            record.Outcome = ImportOutcome.Added;
            record.TransactionId = waiting;
            record.PreviousDate = null;
            record.PreviousAmount = null;
            record.WaitingTransactionId = null;
        }
        batch.UndoneAt = null;
        db.ChangeSource = $"Import:{id}";
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static ValidationProblem Problem(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
