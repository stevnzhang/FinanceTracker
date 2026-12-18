using FinanceTracker.Api.Modules.Ingestion.Domain;

namespace FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;

public enum ImportFileStatus { Ready, NeedsColumns, Error }

/// <summary>Only unusual rows carry a tag</summary>
public enum ImportRowTag { PossibleDuplicate, AlreadyImported }

/// <summary>What each column of a file means, how its amounts are signed and how its dates are written</summary>
public sealed record ColumnChoice(List<ColumnRole> Roles, bool PurchasesPositive, string DateLayout);

/// <summary>The first rows of a file, so the user can say what each column is</summary>
public sealed record PreviewColumns(List<string> Header, List<List<string>> Sample, ColumnChoice Mapping);

public sealed record PreviewRow(int Line, DateOnly Date, string Description, decimal Amount, ImportRowTag? Tag);

public sealed record PreviewFile(
    string FileName, ImportFileStatus Status, string? Error, Guid? AccountId, string? AccountName,
    PreviewColumns? Columns, List<PreviewRow>? Rows, int ToImport);

public sealed record ImportAccount(Guid Id, string Name);

public sealed record PreviewResponse(List<PreviewFile> Files, List<ImportAccount> Accounts);

public sealed record ImportedBatch(Guid Id, Guid AccountId, string AccountName, string FileName, int Added);

public sealed record ImportResponse(List<ImportedBatch> Batches, int ToReview, int AlreadyImported, int Merged);

/// <summary>The form field "mappings" is a JSON array of these, one per file whose columns the user chose</summary>
public sealed record MappingInput(
    string FileName, Guid? AccountId, List<ColumnRole> Roles, bool PurchasesPositive, string DateLayout, bool SaveFormat = false);

/// <summary>The upload: 1 to 10 CSV files and, for files whose columns were chosen, the JSON array of MappingInput</summary>
public sealed class ImportForm
{
    public IFormFileCollection Files { get; set; } = null!;
    public string? Mappings { get; set; }
}
