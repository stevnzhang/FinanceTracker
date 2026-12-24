using FinanceTracker.Api.Modules.Ingestion.Domain;

namespace FinanceTracker.Api.Modules.Ingestion.Features.Inbox;

/// <summary>One waiting import with what the app made of it; Description is the bank's own text</summary>
public sealed record InboxItem(
    Guid TransactionId, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, string Description,
    Guid? PayeeId, string PayeeName, bool NewPayee, Guid? CategoryId, Guid? TransferAccountId, SuggestionReason Reason, string? Notes = null);

/// <summary>The earlier transaction a possible duplicate may repeat; one still waiting has its suggested payee and no category</summary>
public sealed record ExistingTransaction(string? PayeeName, string? CategoryName, string Description, DateOnly Date, string AccountName, bool Waiting);

public sealed record InboxDuplicate(
    Guid TransactionId, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, string Description,
    Guid? PayeeId, string PayeeName, bool NewPayee, Guid? CategoryId, Guid? TransferAccountId, SuggestionReason Reason, ExistingTransaction Existing);

/// <summary>The day of the newest import still counted and the accounts imported on that day</summary>
public sealed record LastImport(DateOnly Date, List<string> AccountNames);

/// <summary>One of your own entries a waiting row may be</summary>
public sealed record YourEntry(
    Guid TransactionId, string? PayeeName, string? CategoryName, bool Split, string? TransferAccountName, DateOnly Date, string AccountName, decimal Amount);

/// <summary>A waiting import that may be an entry you made by hand; candidates are closest date first</summary>
public sealed record InboxMerge(
    Guid TransactionId, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, string Description,
    Guid? PayeeId, string PayeeName, bool NewPayee, Guid? CategoryId, Guid? TransferAccountId, SuggestionReason Reason, List<YourEntry> Candidates);

public sealed record InboxResponse(
    List<InboxItem> NeedsYou, List<InboxDuplicate> Duplicates, List<InboxMerge> Merges, List<InboxItem> LooksRight, LastImport? LastImport);

public sealed record InboxCountResponse(int Count);

/// <summary>One import to confirm with a category, or as a transfer to or from an account; exactly one of the two. An exception to its payee, such as a row left out of a link, teaches nothing</summary>
public sealed record ConfirmItem(Guid TransactionId, string PayeeName, Guid? CategoryId, Guid? TransferAccountId = null, bool Teaches = true, string? Notes = null);

public sealed record ConfirmRequest(List<ConfirmItem> Items);

/// <summary>The receipt, to send back to undo, with how many were confirmed</summary>
public sealed record ConfirmResponse(
    int Confirmed, List<Guid> TransactionIds, List<Guid> CreatedPayeeIds, List<UsualChangeDto> UsualChanges, List<BankNameChangeDto> BankNameChanges,
    List<ConfirmedTransferDto> Transfers);

public sealed record UsualChangeDto(Guid PayeeId, Guid? PreviousCategoryId, Guid? PreviousTransferAccountId = null);

/// <summary>A transfer a review made: the import, its other side if any, and whether the review created that side</summary>
public sealed record ConfirmedTransferDto(Guid TransactionId, Guid? OtherTransactionId, bool Created);

public sealed record BankNameChangeDto(string Name, Guid PayeeId, Guid? PreviousPayeeId);

/// <summary>What a review changed, as returned when confirming</summary>
public sealed record UndoConfirmRequest(
    List<Guid> TransactionIds, List<Guid> CreatedPayeeIds, List<UsualChangeDto> UsualChanges, List<BankNameChangeDto> BankNameChanges,
    List<ConfirmedTransferDto>? Transfers = null);

public sealed record RemoveResponse(DateTimeOffset RemovedAt);

public sealed record RestoreRequest(DateTimeOffset RemovedAt);

/// <summary>FromBank: a bank record is part of it; Waiting: your entry in an account you import into, not matched yet</summary>
public enum BankRecordStatus { FromBank, Waiting }

public sealed record BankRecordResponse(BankRecordStatus Status, string? Description, DateTimeOffset? ImportedAt);

public sealed record MergeRequest(Guid EntryId);

/// <summary>What a merge changed, to send back to undo it</summary>
public sealed record MergeResponse(
    Guid EntryId, Guid WaitingTransactionId, DateTimeOffset RemovedAt, DateOnly PreviousDate, decimal PreviousAmount, BankNameChangeDto? BankNameChange);
