using System.Text;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;

/// <summary>A file as received; Problem is set when it can't be read at all</summary>
internal sealed record UploadedFile(string FileName, string? Text, string? Problem);

internal sealed record PlannedRow(Guid RecordId, ParsedRow Row, string Cleaned, ImportOutcome Outcome, Guid? DuplicateOfRecordId, string? ExternalId = null, string? MerchantName = null)
{
    /// <summary>Made up front so the record and its waiting transaction can point at each other</summary>
    public Guid? TransactionId { get; } = Outcome == ImportOutcome.AlreadyImported ? null : Guid.CreateVersion7();
}

internal sealed record FilePlan(
    string FileName, ImportFileStatus Status, string? Error, ImportTarget? Account, PreviewColumns? Columns,
    ColumnMapping? Mapping, string? Signature, bool SaveFormat, IReadOnlyList<PlannedRow> Rows)
{
    public int ToImport => Rows.Count(r => r.Outcome != ImportOutcome.AlreadyImported);
}

/// <summary>An imported row that later rows are compared with</summary>
internal sealed record EarlierRecord(Guid Id, DateOnly Date, decimal Amount, string Cleaned);

/// <summary>Works out, for every file, which account and columns it uses and what happens to each row; preview and import both use it</summary>
internal sealed class ImportPlanner(AppDbContext db, LedgerImports ledger)
{
    public const int MaxFiles = 10;
    public const int MaxFileBytes = 5 * 1024 * 1024;
    private const int SampleRows = 3;

    public async Task<List<FilePlan>> PlanAsync(IReadOnlyList<UploadedFile> files, IReadOnlyList<MappingInput> mappings, CancellationToken ct)
    {
        var earlierByAccount = new Dictionary<Guid, List<EarlierRecord>>();
        var unused = mappings.ToList();
        var plans = new List<FilePlan>();

        foreach (var file in files)
        {
            var chosen = unused.FirstOrDefault(m => string.Equals(m.FileName, file.FileName, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null)
                unused.Remove(chosen);

            var plan = await PlanFileAsync(file, chosen, earlierByAccount, ct);
            plans.Add(plan);
            if (plan.Status == ImportFileStatus.Ready)
                earlierByAccount[plan.Account!.Id].AddRange(plan.Rows
                    .Where(r => r.Outcome != ImportOutcome.AlreadyImported)
                    .Select(r => new EarlierRecord(r.RecordId, r.Row.Date, r.Row.Amount, r.Cleaned)));
        }
        return plans;
    }

    private async Task<FilePlan> PlanFileAsync(
        UploadedFile file, MappingInput? chosen, Dictionary<Guid, List<EarlierRecord>> earlierByAccount, CancellationToken ct)
    {
        FilePlan Fail(string message) => new(file.FileName, ImportFileStatus.Error, message, null, null, null, null, false, []);
        if (file.Problem is not null)
            return Fail(file.Problem);

        try
        {
            var table = CsvReader.Read(file.Text!);
            var signature = HeaderSignature.Of(table.Header);
            var saveFormat = chosen?.SaveFormat ?? false;

            ImportTarget? account;
            ColumnMapping mapping;
            if (chosen is not null)
            {
                if (chosen.Roles.Count != table.Header.Count)
                    return Fail("The columns don't match this file");
                mapping = new ColumnMapping(chosen.Roles, chosen.PurchasesPositive, chosen.DateLayout ?? "");
                account = chosen.AccountId is { } id ? await ledger.FindTargetAsync(id, ct) : null;
                if (chosen.AccountId is not null && account is not { CanImport: true })
                    return Fail("That account can't take imports");
            }
            else
            {
                (account, var saved) = await FindSavedFormatAsync(signature, ct);
                mapping = saved ?? ColumnGuess.Guess(table);
            }

            if (account is null || !mapping.IsComplete)
                return NeedsColumns(file.FileName, table, mapping, account, signature, saveFormat);

            var parsed = RowReader.Read(table, mapping);
            if (parsed.Count == 0)
                return Fail("The file has no rows");

            if (!earlierByAccount.TryGetValue(account.Id, out var earlier))
                earlierByAccount[account.Id] = earlier = await EarlierRecordsAsync(account.Id, ct);

            return new FilePlan(file.FileName, ImportFileStatus.Ready, null, account, ColumnsOf(table, mapping), mapping, signature, saveFormat,
                Classify(parsed, earlier));
        }
        catch (ImportFileException e)
        {
            return Fail(e.Message);
        }
    }

    private static FilePlan NeedsColumns(string fileName, CsvTable table, ColumnMapping mapping, ImportTarget? account, string signature, bool saveFormat) =>
        new(fileName, ImportFileStatus.NeedsColumns, null, account, ColumnsOf(table, mapping), mapping, signature, saveFormat, []);

    private static PreviewColumns ColumnsOf(CsvTable table, ColumnMapping mapping) => new(
        table.Header.ToList(), table.Rows.Take(SampleRows).Select(r => r.ToList()).ToList(),
        new ColumnChoice(mapping.Roles.ToList(), mapping.PurchasesPositive, mapping.DateLayout));

    /// <summary>The one importable account whose saved columns fit this header; none when no account or several do</summary>
    private async Task<(ImportTarget? Account, ColumnMapping? Mapping)> FindSavedFormatAsync(string signature, CancellationToken ct)
    {
        var formats = await db.Set<ImportFormat>().Where(f => f.HeaderSignature == signature).ToListAsync(ct);
        var fits = new List<(ImportTarget Account, ColumnMapping Mapping)>();
        foreach (var format in formats)
            if (await ledger.FindTargetAsync(format.AccountId, ct) is { CanImport: true } target)
                fits.Add((target, format.ToMapping()));
        return fits.Count == 1 ? fits[0] : (null, null);
    }

    private async Task<List<EarlierRecord>> EarlierRecordsAsync(Guid accountId, CancellationToken ct) =>
        await db.Set<ImportRecord>()
            .Where(r => r.Outcome != ImportOutcome.AlreadyImported)
            .Join(db.Set<ImportBatch>().Where(b => b.AccountId == accountId && b.UndoneAt == null), r => r.BatchId, b => b.Id, (r, _) => r)
            .Select(r => new EarlierRecord(r.Id, r.Date, r.Amount, r.CleanedDescription))
            .ToListAsync(ct);

    /// <summary>
    /// The first N rows with a key the account already holds N times are skipped; a row sharing only date and amount
    /// with an earlier record is a possible duplicate; rows of the same file never count against each other
    /// </summary>
    internal static List<PlannedRow> Classify(IReadOnlyList<ParsedRow> rows, IReadOnlyList<EarlierRecord> earlier)
    {
        var remaining = earlier.GroupBy(e => (e.Date, e.Amount, e.Cleaned)).ToDictionary(g => g.Key, g => g.Count());
        var sameDay = earlier.ToLookup(e => (e.Date, e.Amount));
        var planned = new List<PlannedRow>();
        foreach (var row in rows)
        {
            var cleaned = Descriptions.Clean(row.Description);
            var key = (row.Date, row.Amount, cleaned);
            var id = Guid.CreateVersion7();
            if (remaining.TryGetValue(key, out var count) && count > 0)
            {
                remaining[key] = count - 1;
                planned.Add(new PlannedRow(id, row, cleaned, ImportOutcome.AlreadyImported, null));
                continue;
            }
            var other = sameDay[(row.Date, row.Amount)].FirstOrDefault(e => e.Cleaned != cleaned);
            planned.Add(other is null
                ? new PlannedRow(id, row, cleaned, ImportOutcome.Added, null)
                : new PlannedRow(id, row, cleaned, ImportOutcome.PossibleDuplicate, other.Id));
        }
        return planned;
    }

    /// <summary>Reads what the browser sent; a file that is too big or empty is reported by name</summary>
    public static async Task<UploadedFile> ReadAsync(IFormFile file, CancellationToken ct)
    {
        var name = Path.GetFileName(file.FileName);
        if (file.Length > MaxFileBytes)
            return new UploadedFile(name, null, "The file is bigger than 5 MB");
        using var reader = new StreamReader(file.OpenReadStream(), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        return new UploadedFile(name, await reader.ReadToEndAsync(ct), null);
    }
}
