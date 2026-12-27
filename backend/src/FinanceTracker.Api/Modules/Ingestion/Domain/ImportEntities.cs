using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>What happened to one row of a file</summary>
public enum ImportOutcome { Added, PossibleDuplicate, AlreadyImported, Merged }

/// <summary>What the bank did to a record after you confirmed it, until you decide</summary>
public enum BankChange { Removed, Amount }

/// <summary>The columns of one account's file layout, remembered so the next file with the same header needs no questions</summary>
public sealed class ImportFormat : Record
{
    public Guid AccountId { get; set; }
    public string HeaderSignature { get; set; } = "";

    /// <summary>Role names joined by commas, in column order</summary>
    public string Roles { get; set; } = "";
    public bool PurchasesPositive { get; set; }
    public string DateLayout { get; set; } = "";

    public ColumnMapping ToMapping() =>
        new(Roles.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<ColumnRole>).ToList(), PurchasesPositive, DateLayout);

    public static string JoinRoles(IEnumerable<ColumnRole> roles) => string.Join(',', roles);
}

/// <summary>One imported file; undoing it sets UndoneAt</summary>
public sealed class ImportBatch : Record
{
    public const int MaxFileNameLength = 255;

    public Guid AccountId { get; set; }
    public string FileName { get; set; } = "";
    public int RowCount { get; set; }
    public DateTimeOffset? UndoneAt { get; set; }
}

/// <summary>One row of an imported file, kept as received</summary>
public sealed class ImportRecord : Record
{
    public const int MaxBankCategoryLength = 100;

    public Guid BatchId { get; set; }
    public int Line { get; set; }
    public string Raw { get; set; } = "";
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string CleanedDescription { get; set; } = "";

    /// <summary>The bank's own category for the row, when the file has one</summary>
    public string? BankCategory { get; set; }
    public ImportOutcome Outcome { get; set; }

    /// <summary>The transaction this row made or merged into; none when it was already imported</summary>
    public Guid? TransactionId { get; set; }

    /// <summary>For a merged row, the date and amount of your entry before the bank's replaced them</summary>
    public DateOnly? PreviousDate { get; set; }
    public decimal? PreviousAmount { get; set; }

    /// <summary>For a row merged from the Inbox, the waiting transaction that was removed, kept so the merge can be undone</summary>
    public Guid? WaitingTransactionId { get; set; }

    /// <summary>You chose Keep both for a row that matched your entries, so it isn't offered a merge again</summary>
    public bool KeptSeparate { get; set; }

    /// <summary>The earlier record this one may repeat</summary>
    public Guid? DuplicateOfRecordId { get; set; }

    /// <summary>The bank's own id for a synced row</summary>
    public string? ExternalId { get; set; }
    public BankChange? BankChange { get; set; }
    public decimal? BankNewAmount { get; set; }

    /// <summary>The merchant's name as a connected bank gives it, tidier than its text</summary>
    public string? MerchantName { get; set; }
}
