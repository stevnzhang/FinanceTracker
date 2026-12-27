using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;

public static class ImportEndpoints
{
    private const long MaxRequestBytes = 60 * 1024 * 1024;
    internal const long ImportLock = 1;

    private static readonly JsonSerializerOptions MappingJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // The session cookie is SameSite=Strict, so another site can't make the browser send it; antiforgery tokens would add nothing
    public static void MapImportEndpoints(this IEndpointRouteBuilder api)
    {
        var imports = api.MapGroup("/imports").WithTags("Imports");
        imports.MapPost("/preview", Preview).WithName("PreviewImport").DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));
        imports.MapPost("", Import).WithName("ImportFiles").DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));
    }

    private static async Task<Results<Ok<PreviewResponse>, ValidationProblem>> Preview(
        [FromForm] ImportForm form, ImportPlanner planner, LedgerImports ledger, CancellationToken ct)
    {
        if (Check(form, out var inputs) is { } refused)
            return refused;

        var plans = await planner.PlanAsync(await ReadAllAsync(form.Files, ct), inputs, ct);
        var accounts = (await ledger.ListTargetsAsync(ct)).Select(a => new ImportAccount(a.Id, a.Name)).ToList();
        return TypedResults.Ok(new PreviewResponse(plans.Select(ToPreview).ToList(), accounts));
    }

    /// <summary>Everything or nothing: each file becomes one batch of records and waiting transactions in one database transaction</summary>
    private static async Task<Results<Ok<ImportResponse>, ValidationProblem>> Import(
        [FromForm] ImportForm form, ImportPlanner planner, LedgerImports ledger, LedgerMerges merges, MergeFinder finder,
        AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (Check(form, out var inputs) is { } refused)
            return refused;

        var files = await ReadAllAsync(form.Files, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Imports take turns, so one sent twice at once sees the rows the first added
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ImportLock})", ct);

        var plans = await planner.PlanAsync(files, inputs, ct);
        if (plans.FirstOrDefault(p => p.Status != ImportFileStatus.Ready) is { } bad)
            return Problem("files", $"{bad.FileName}: {bad.Error ?? "Pick the account and columns first"}");

        var intoEntries = await EntriesToMergeAsync(plans, finder, ct);
        var merged = 0;
        // Last file wins when several files of one account ask to save their columns
        var formatFiles = plans.Where(p => p.SaveFormat).GroupBy(p => p.Account!.Id).Select(g => g.Last()).ToHashSet();
        var batches = new List<ImportedBatch>();

        try
        {
            foreach (var plan in plans)
            {
                var batch = new ImportBatch
                {
                    Id = Guid.CreateVersion7(),
                    AccountId = plan.Account!.Id,
                    FileName = Truncate(plan.FileName),
                    RowCount = plan.Rows.Count,
                };
                db.ChangeSource = $"Import:{batch.Id}";

                if (formatFiles.Contains(plan))
                    await ReplaceFormatAsync(db, plan, clock.GetUtcNow(), ct);

                // A file whose rows were all imported before makes no batch, so there is nothing to list or undo
                if (plan.ToImport == 0)
                {
                    await db.SaveChangesAsync(ct);
                    continue;
                }

                var (lines, mergedHere) = await AddBatchAsync(plan, batch, intoEntries, ledger, merges, db, ct);
                merged += mergedHere;
                await db.SaveChangesAsync(ct);
                batches.Add(new ImportedBatch(batch.Id, plan.Account.Id, plan.Account.Name, plan.FileName, lines));
            }
            await transaction.CommitAsync(ct);
        }
        finally
        {
            db.ChangeSource = "Manual";
        }
        var already = plans.Sum(p => p.Rows.Count(r => r.Outcome == ImportOutcome.AlreadyImported));
        return TypedResults.Ok(new ImportResponse(batches, batches.Sum(b => b.Added), already, merged));
    }

    /// <summary>Saves a file's or a sync's rows as one batch, merging the ones that are your entries; returns how many wait and how many merged</summary>
    internal static async Task<(int Waiting, int Merged)> AddBatchAsync(
        FilePlan plan, ImportBatch batch, Dictionary<Guid, Guid> intoEntries, LedgerImports ledger, LedgerMerges merges, AppDbContext db, CancellationToken ct)
    {
        var merged = 0;
        db.Add(batch);
        foreach (var row in plan.Rows)
        {
            MergeReceipt? receipt = null;
            if (intoEntries.TryGetValue(row.RecordId, out var entryId))
            {
                receipt = await merges.MergeAsync(entryId, row.Row.Date, row.Row.Amount, Descriptions.LearnedName(row.Cleaned), ct, row.ExternalId is not null);
                merged++;
            }
            db.Add(ToRecord(batch.Id, row, receipt));
        }

        // Oldest day first; banks list newest first, so rows of one day go in reverse file order
        var lines = plan.Rows.Where(r => r.TransactionId is not null && !intoEntries.ContainsKey(r.RecordId))
            .OrderBy(r => r.Row.Date).ThenByDescending(r => r.Row.Line)
            .Select(r => new ImportedLine(r.TransactionId!.Value, r.Row.Date, r.Row.Amount,
                r.ExternalId is null ? null : Descriptions.LearnedName(r.Cleaned)))
            .ToList();
        await ledger.AddWaitingAsync(plan.Account!.Id, lines, ct);
        return (lines.Count, merged);
    }

    /// <summary>
    /// Rows to add that match exactly one of your entries which no other row of this import matches; they merge instead of waiting.
    /// The key is the row's record id, the value your entry's id
    /// </summary>
    internal static async Task<Dictionary<Guid, Guid>> EntriesToMergeAsync(List<FilePlan> plans, MergeFinder finder, CancellationToken ct)
    {
        var rows = plans.SelectMany(p => p.Rows.Where(r => r.Outcome == ImportOutcome.Added)
                .Select(r => new RowToMatch(r.RecordId, p.Account!.Id, r.Row.Date, r.Row.Amount, null)))
            .ToList();
        var candidates = await finder.FindAsync(rows, ct);
        var claims = candidates.Values.SelectMany(c => c).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.Count());
        return candidates.Where(c => c.Value.Count == 1 && claims[c.Value[0].Id] == 1).ToDictionary(c => c.Key, c => c.Value[0].Id);
    }

    private static ImportRecord ToRecord(Guid batchId, PlannedRow row, MergeReceipt? merge) => new()
    {
        Id = row.RecordId,
        BatchId = batchId,
        Line = row.Row.Line,
        Raw = row.Row.Raw,
        Date = row.Row.Date,
        Amount = row.Row.Amount,
        Description = row.Row.Description,
        CleanedDescription = row.Cleaned,
        BankCategory = row.Row.BankCategory is { Length: > ImportRecord.MaxBankCategoryLength } c
            ? c[..ImportRecord.MaxBankCategoryLength] : row.Row.BankCategory,
        ExternalId = row.ExternalId,
        MerchantName = row.MerchantName,
        Outcome = merge is null ? row.Outcome : ImportOutcome.Merged,
        TransactionId = merge?.EntryId ?? row.TransactionId,
        PreviousDate = merge?.PreviousDate,
        PreviousAmount = merge?.PreviousAmount,
        DuplicateOfRecordId = row.DuplicateOfRecordId,
    };

    // The old format is retired and saved first, since only one may be live per account
    private static async Task ReplaceFormatAsync(AppDbContext db, FilePlan plan, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var old in await db.Set<ImportFormat>().Where(f => f.AccountId == plan.Account!.Id).ToListAsync(ct))
            old.DeletedAt = now;
        await db.SaveChangesAsync(ct);
        db.Add(new ImportFormat
        {
            Id = Guid.CreateVersion7(),
            AccountId = plan.Account!.Id,
            HeaderSignature = plan.Signature!,
            Roles = ImportFormat.JoinRoles(plan.Mapping!.Roles),
            PurchasesPositive = plan.Mapping.PurchasesPositive,
            DateLayout = plan.Mapping.DateLayout,
        });
    }

    private static PreviewFile ToPreview(FilePlan plan) => new(
        plan.FileName, plan.Status, plan.Error, plan.Account?.Id, plan.Account?.Name, plan.Columns,
        plan.Status == ImportFileStatus.Ready
            ? plan.Rows.Select(r => new PreviewRow(r.Row.Line, r.Row.Date, r.Row.Description, r.Row.Amount, r.Outcome switch
            {
                ImportOutcome.PossibleDuplicate => ImportRowTag.PossibleDuplicate,
                ImportOutcome.AlreadyImported => ImportRowTag.AlreadyImported,
                _ => null,
            })).ToList()
            : null,
        plan.ToImport);

    private static string Truncate(string name) =>
        name.Length <= ImportBatch.MaxFileNameLength ? name : name[..ImportBatch.MaxFileNameLength];

    private static async Task<List<UploadedFile>> ReadAllAsync(IFormFileCollection files, CancellationToken ct)
    {
        var read = new List<UploadedFile>();
        foreach (var file in files)
            read.Add(await ImportPlanner.ReadAsync(file, ct));
        return read;
    }

    /// <summary>A problem to answer with, or null when the request is acceptable</summary>
    private static ValidationProblem? Check(ImportForm form, out List<MappingInput> inputs)
    {
        inputs = [];
        if (form.Files.Count is 0 or > ImportPlanner.MaxFiles)
            return Problem("files", $"Choose 1 to {ImportPlanner.MaxFiles} files");
        if (string.IsNullOrWhiteSpace(form.Mappings))
            return null;
        try
        {
            inputs = JsonSerializer.Deserialize<List<MappingInput>>(form.Mappings, MappingJson) ?? [];
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return Problem("mappings", "The column choices couldn't be read");
        }
        return inputs.Any(m => m.Roles is null || m.FileName is null) ? Problem("mappings", "The column choices couldn't be read") : null;
    }

    private static ValidationProblem Problem(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
