using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.Inbox;

public static class InboxEndpoints
{
    private const int MaxConfirm = 500;

    // The session cookie is SameSite=Strict, so JSON posts need no antiforgery token
    public static void MapInboxEndpoints(this IEndpointRouteBuilder api)
    {
        var inbox = api.MapGroup("/inbox").WithTags("Inbox").AddEndpointFilter(LedgerRuleFilter.ReportBrokenRules);
        inbox.MapGet("", GetInbox).WithName("GetInbox");
        inbox.MapGet("/count", GetCount).WithName("GetInboxCount");
        inbox.MapPost("/confirm", Confirm).WithName("ConfirmInbox");
        inbox.MapPost("/confirm/undo", UndoConfirm).WithName("UndoConfirmInbox");
        inbox.MapPost("/{transactionId:guid}/keep", Keep).WithName("KeepInboxDuplicate");
        inbox.MapPost("/{transactionId:guid}/keep/undo", UndoKeep).WithName("UndoKeepInboxDuplicate");
        inbox.MapPost("/{transactionId:guid}/remove", Remove).WithName("RemoveInboxDuplicate");
        inbox.MapPost("/{transactionId:guid}/remove/undo", UndoRemove).WithName("UndoRemoveInboxDuplicate");
        inbox.MapPost("/{transactionId:guid}/merge", Merge).WithName("MergeInboxItem");
        inbox.MapPost("/{transactionId:guid}/merge/undo", UndoMerge).WithName("UndoMergeInboxItem");
        inbox.MapPost("/{transactionId:guid}/separate", Separate).WithName("KeepInboxItemSeparate");
        inbox.MapPost("/{transactionId:guid}/separate/undo", UndoSeparate).WithName("UndoKeepInboxItemSeparate");
        api.MapGet("/transactions/{transactionId:guid}/bank-record", GetBankRecord).WithName("GetBankRecord").WithTags("Inbox");
    }

    /// <summary>Every waiting import of a file not undone, newest first, in the section it belongs to; payees and categories are worked out now</summary>
    private static async Task<Ok<InboxResponse>> GetInbox(
        AppDbContext db, LedgerInbox ledger, LedgerImports imports, MergeFinder finder, TimeProvider clock, CancellationToken ct)
    {
        var waiting = await ledger.WaitingAsync(ct);
        var waitingIds = waiting.Select(w => w.Id).ToList();
        var records = (await LiveRecords(db).Where(r => waitingIds.Contains(r.TransactionId!.Value)).ToListAsync(ct))
            .ToDictionary(r => r.TransactionId!.Value);
        var payees = await ledger.PayeesAsync(ct);
        var categories = await ledger.CategoriesAsync(ct);
        var accounts = await ledger.ActiveAccountIdsAsync(ct);

        var earlierIds = records.Values.Where(r => r.Outcome == ImportOutcome.PossibleDuplicate && r.DuplicateOfRecordId != null)
            .Select(r => r.DuplicateOfRecordId!.Value).ToList();
        var earlier = await db.Set<ImportRecord>().Where(r => earlierIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var described = (await ledger.DescribeAsync(earlier.Values.Where(r => r.TransactionId != null).Select(r => r.TransactionId!.Value).ToList(), ct))
            .ToDictionary(s => s.Id);

        var rows = new List<(InboxItem Item, Suggestion Suggestion, ExistingTransaction? Existing, ImportRecord Record)>();
        foreach (var w in waiting)
        {
            if (!records.TryGetValue(w.Id, out var record))
                continue;
            var s = Matching.Suggest(record.CleanedDescription, record.BankCategory, payees, categories, w.AccountId, accounts);
            var item = new InboxItem(w.Id, w.AccountId, w.AccountName, w.Date, w.Amount, record.Description,
                s.PayeeId, s.PayeeName, s.IsNewPayee, s.CategoryId, s.TransferAccountId, s.Reason);

            var existing = record.Outcome == ImportOutcome.PossibleDuplicate && record.DuplicateOfRecordId is { } of
                && earlier.TryGetValue(of, out var before) && before.TransactionId is { } id && described.TryGetValue(id, out var summary)
                    ? summary.IsWaiting
                        ? new ExistingTransaction(Matching.Suggest(before.CleanedDescription, before.BankCategory, payees, categories, Guid.Empty, accounts).PayeeName,
                            null, before.Description, summary.Date, summary.AccountName, true)
                        : new ExistingTransaction(summary.PayeeName, summary.CategoryName, before.Description, summary.Date, summary.AccountName, false)
                    : null;
            rows.Add((item, s, existing, record));
        }

        // Duplicates come first; a row you chose to keep separate is never offered a merge
        var candidates = await finder.FindAsync(rows
            .Where(r => r.Existing is null && r.Record.Outcome == ImportOutcome.Added && !r.Record.KeptSeparate)
            .Select(r => new RowToMatch(r.Item.TransactionId, r.Item.AccountId, r.Item.Date, r.Item.Amount, r.Suggestion.PayeeId))
            .ToList(), ct);

        var needsYou = new List<InboxItem>();
        var duplicates = new List<InboxDuplicate>();
        var merges = new List<InboxMerge>();
        var looksRight = new List<InboxItem>();
        foreach (var (item, s, existing, _) in rows)
        {
            if (existing is not null)
                duplicates.Add(new InboxDuplicate(item.TransactionId, item.AccountId, item.AccountName, item.Date, item.Amount, item.Description,
                    item.PayeeId, item.PayeeName, item.NewPayee, item.CategoryId, item.TransferAccountId, item.Reason, existing));
            else if (candidates.TryGetValue(item.TransactionId, out var yours) && yours.Count > 0)
                merges.Add(new InboxMerge(item.TransactionId, item.AccountId, item.AccountName, item.Date, item.Amount, item.Description,
                    item.PayeeId, item.PayeeName, item.NewPayee, item.CategoryId, item.TransferAccountId, item.Reason, yours.Select(ToYourEntry).ToList()));
            else if (s.Section == InboxSection.LooksRight)
                looksRight.Add(item);
            else
                needsYou.Add(item);
        }
        return TypedResults.Ok(new InboxResponse(needsYou, duplicates, merges, looksRight, await LastImportAsync(db, imports, clock, ct)));
    }

    private static YourEntry ToYourEntry(ProvisionalEntry e) =>
        new(e.Id, e.PayeeName, e.CategoryName, e.IsSplit, e.TransferAccountName, e.Date, e.AccountName, e.Amount);

    private static async Task<LastImport?> LastImportAsync(AppDbContext db, LedgerImports imports, TimeProvider clock, CancellationToken ct)
    {
        var batches = await db.Set<ImportBatch>().Where(b => b.UndoneAt == null).OrderByDescending(b => b.CreatedAt).Take(200).ToListAsync(ct);
        if (batches.Count == 0)
            return null;

        DateOnly Local(ImportBatch b) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(b.CreatedAt, clock.LocalTimeZone).DateTime);
        var date = Local(batches[0]);
        var accountIds = batches.Where(b => Local(b) == date).Select(b => b.AccountId).Distinct().ToList();
        var names = new List<string>();
        foreach (var accountId in accountIds)
            if (await imports.FindTargetAsync(accountId, ct) is { } account)
                names.Add(account.Name);
        return new LastImport(date, names.Order(StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static async Task<Ok<InboxCountResponse>> GetCount(LedgerInbox ledger, CancellationToken ct) =>
        TypedResults.Ok(new InboxCountResponse(await ledger.WaitingCountAsync(ct)));

    /// <summary>Confirms the imports as one step and teaches the app from each; nothing changes if one can't be confirmed</summary>
    private static async Task<Results<Ok<ConfirmResponse>, ValidationProblem>> Confirm(
        ConfirmRequest request, AppDbContext db, LedgerInbox ledger, TimeProvider clock, CancellationToken ct)
    {
        if (request?.Items is not { Count: > 0 and <= MaxConfirm } items)
            return Problem("items", $"Choose 1 to {MaxConfirm} transactions");
        if (items.Select(i => i.TransactionId).Distinct().Count() != items.Count)
            return Problem("items", "Each transaction can be reviewed once");

        var ids = items.Select(i => i.TransactionId).ToList();
        var records = await LiveRecords(db).Where(r => ids.Contains(r.TransactionId!.Value)).ToDictionaryAsync(r => r.TransactionId!.Value, ct);
        if (records.Count != items.Count)
            return Problem("items", "Some of those transactions can't be reviewed");

        var lines = items.Select(i => new ConfirmLine(i.TransactionId, i.PayeeName, i.CategoryId,
            Descriptions.BankName(records[i.TransactionId].CleanedDescription), i.TransferAccountId)).ToList();
        var receipt = await ledger.ConfirmAsync(lines, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new ConfirmResponse(
            receipt.TransactionIds.Count, [.. receipt.TransactionIds], [.. receipt.CreatedPayeeIds],
            receipt.UsualChanges.Select(c => new UsualChangeDto(c.PayeeId, c.PreviousCategoryId, c.PreviousTransferAccountId)).ToList(),
            receipt.BankNameChanges.Select(c => new BankNameChangeDto(c.Name, c.PayeeId, c.PreviousPayeeId)).ToList(),
            receipt.Transfers.Select(t => new ConfirmedTransferDto(t.TransactionId, t.OtherTransactionId, t.Created)).ToList()));
    }

    private static async Task<Results<NoContent, ValidationProblem>> UndoConfirm(
        UndoConfirmRequest request, AppDbContext db, LedgerInbox ledger, TimeProvider clock, CancellationToken ct)
    {
        if (request?.TransactionIds is not { Count: > 0 and <= MaxConfirm })
            return Problem("transactionIds", $"Send the 1 to {MaxConfirm} transactions to put back");

        var receipt = new ConfirmReceipt(
            request.TransactionIds, request.CreatedPayeeIds ?? [],
            (request.UsualChanges ?? []).Select(c => new UsualChange(c.PayeeId, c.PreviousCategoryId, c.PreviousTransferAccountId)).ToList(),
            (request.BankNameChanges ?? []).Select(c => new BankNameChange(c.Name, c.PayeeId, c.PreviousPayeeId)).ToList(),
            (request.Transfers ?? []).Select(t => new ConfirmedTransfer(t.TransactionId, t.OtherTransactionId, t.Created)).ToList());
        var takenBack = await ledger.UndoConfirmAsync(receipt, clock.GetUtcNow(), ct);
        await WaitingAgain.PutBackRecordsAsync(db, ledger, takenBack, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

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

        // The database keeps microseconds, so the time handed back must too
        var now = clock.GetUtcNow();
        now = new DateTimeOffset(now.Ticks - now.Ticks % 10, TimeSpan.Zero);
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

    /// <summary>What the bank's file said about a transaction made from it, or that your entry is still waiting for its bank record</summary>
    private static async Task<Results<Ok<BankRecordResponse>, NotFound>> GetBankRecord(
        Guid transactionId, AppDbContext db, LedgerInbox ledger, LedgerMerges merges, CancellationToken ct)
    {
        var found = await LiveRecords(db).Where(r => r.TransactionId == transactionId)
            .Join(db.Set<ImportBatch>(), r => r.BatchId, b => b.Id, (r, b) => new { r.Description, b.CreatedAt })
            .SingleOrDefaultAsync(ct);
        if (found is not null)
            return (await ledger.DescribeAsync([transactionId], ct)).Count == 0
                ? TypedResults.NotFound()
                : TypedResults.Ok(new BankRecordResponse(BankRecordStatus.FromBank, found.Description, found.CreatedAt));

        if (await merges.ProvisionalAccountAsync(transactionId, ct) is { } accountId
            && await db.Set<ImportBatch>().AnyAsync(b => b.AccountId == accountId && b.UndoneAt == null, ct))
            return TypedResults.Ok(new BankRecordResponse(BankRecordStatus.Waiting, null, null));
        return TypedResults.NotFound();
    }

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
        var receipt = await merges.MergeAsync(request!.EntryId, record.Date, record.Amount, Descriptions.BankName(record.CleanedDescription), ct);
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
            accountId, await inbox.ActiveAccountIdsAsync(ct));
        var found = await finder.FindAsync([new RowToMatch(record.Id, accountId, record.Date, record.Amount, suggestion.PayeeId)], ct);
        return found[record.Id];
    }

    // The database keeps microseconds, so the time handed back must too
    private static DateTimeOffset Truncated(DateTimeOffset now) => new(now.Ticks - now.Ticks % 10, TimeSpan.Zero);

    /// <summary>Records of files not undone</summary>
    private static IQueryable<ImportRecord> LiveRecords(AppDbContext db) =>
        db.Set<ImportRecord>().Where(r => r.TransactionId != null)
            .Where(r => db.Set<ImportBatch>().Any(b => b.Id == r.BatchId && b.UndoneAt == null));

    private static async Task<bool> IsWaitingAsync(LedgerInbox ledger, Guid transactionId, CancellationToken ct) =>
        (await ledger.DescribeAsync([transactionId], ct)).Any(s => s.IsWaiting);

    private static ValidationProblem Problem(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
