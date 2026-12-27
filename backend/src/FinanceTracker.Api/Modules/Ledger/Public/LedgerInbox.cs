using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>An active payee with the bank names it has learned</summary>
public sealed record InboxPayee(
    Guid Id, string Name, Guid? UsualCategoryId, IReadOnlyList<string> BankNames, Guid? UsualTransferAccountId = null);

/// <summary>An active income or spending category</summary>
public sealed record InboxCategory(Guid Id, string Name, bool IsIncome);

/// <summary>An import waiting for review</summary>
public sealed record WaitingTransaction(Guid Id, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, int DayOrder, string? Notes);

/// <summary>A few words about a transaction, to show next to one waiting</summary>
public sealed record TransactionSummary(
    Guid Id, DateOnly Date, string AccountName, string? PayeeName, string? CategoryName, bool IsWaiting, decimal Amount, Guid? CategoryId);

/// <summary>One import being reviewed, with a category or with an account it is a transfer to or from; the bank name is what the payee learns, unless the line teaches nothing</summary>
public sealed record ConfirmLine(Guid TransactionId, string PayeeName, Guid? CategoryId, string BankName, Guid? TransferAccountId = null, bool Teaches = true, string? Notes = null);

public sealed record UsualChange(Guid PayeeId, Guid? PreviousCategoryId, Guid? PreviousTransferAccountId = null);

/// <summary>A transfer a review made: the import, its other side (none when that account is tracked by its balance) and whether the review created that side</summary>
public sealed record ConfirmedTransfer(Guid TransactionId, Guid? OtherTransactionId, bool Created);

/// <summary>A bank name now saved on a payee, and the payee that had it before, if any</summary>
public sealed record BankNameChange(string Name, Guid PayeeId, Guid? PreviousPayeeId);

/// <summary>Everything a review changed, so it can be undone</summary>
public sealed record ConfirmReceipt(
    IReadOnlyList<Guid> TransactionIds, IReadOnlyList<Guid> CreatedPayeeIds,
    IReadOnlyList<UsualChange> UsualChanges, IReadOnlyList<BankNameChange> BankNameChanges, IReadOnlyList<ConfirmedTransfer> Transfers);

/// <summary>
/// What the Ingestion module may ask of the ledger to review waiting imports. Nothing here saves: the caller saves,
/// so a review is one database transaction
/// </summary>
public sealed partial class LedgerInbox(AppDbContext db)
{
    private const int TransferWindowDays = 5;

    public async Task<IReadOnlyList<InboxPayee>> PayeesAsync(CancellationToken ct)
    {
        var payees = await db.Set<Payee>().Where(p => p.ArchivedAt == null).OrderBy(p => p.Name).ToListAsync(ct);
        var ids = payees.Select(p => p.Id).ToList();
        var names = (await db.Set<PayeeBankName>().Where(b => ids.Contains(b.PayeeId)).ToListAsync(ct))
            .ToLookup(b => b.PayeeId, b => b.Name);
        return payees.Select(p => new InboxPayee(p.Id, p.Name, p.DefaultCategoryId, names[p.Id].ToList(), p.TransferAccountId)).ToList();
    }

    /// <summary>The ids of accounts that aren't archived</summary>
    public async Task<IReadOnlySet<Guid>> ActiveAccountIdsAsync(CancellationToken ct) =>
        (await db.Set<Account>().Where(a => a.ArchivedAt == null).Select(a => a.Id).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlyList<InboxCategory>> CategoriesAsync(CancellationToken ct) =>
        (await db.Set<Category>().Where(c => c.ArchivedAt == null && c.Role == null).OrderBy(c => c.Name).ToListAsync(ct))
        .Select(c => new InboxCategory(c.Id, c.Name, c.Kind == CategoryKind.Income))
        .ToList();

    public async Task<IReadOnlyList<WaitingTransaction>> WaitingAsync(CancellationToken ct)
    {
        var waiting = await db.Set<Transaction>().Where(t => t.IsWaiting)
            .OrderByDescending(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);
        var accounts = await LedgerQueries.AccountLabelsAsync(db, ct);
        return waiting.Select(t => new WaitingTransaction(t.Id, t.AccountId, accounts.GetValueOrDefault(t.AccountId, ""), t.Date, t.Amount, t.DayOrder, t.Notes)).ToList();
    }

    public Task<int> WaitingCountAsync(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        db.Set<Transaction>().CountAsync(t => t.IsWaiting && (from == null || t.Date >= from) && (to == null || t.Date <= to), ct);

    public async Task<IReadOnlyList<TransactionSummary>> DescribeAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        var accounts = await LedgerQueries.AccountLabelsAsync(db, ct);
        var payees = await db.Set<Payee>().ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var categories = await db.Set<Category>().ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        return transactions.Select(t => new TransactionSummary(
            t.Id, t.Date, accounts.GetValueOrDefault(t.AccountId, ""),
            t.PayeeId is { } payee ? payees.GetValueOrDefault(payee) : null,
            t.Lines.FirstOrDefault()?.CategoryId is { } category ? categories.GetValueOrDefault(category) : null,
            t.IsWaiting, t.Amount, t.Lines.FirstOrDefault()?.CategoryId)).ToList();
    }

    /// <summary>
    /// You looked at a transaction that already counts and kept or changed its category: its payee learns it, as confirming an import does.
    /// A transfer or a split is left as it is
    /// </summary>
    public async Task ReviewAsync(Guid transactionId, Guid? categoryId, string bankName, DateTimeOffset now, CancellationToken ct)
    {
        var transaction = await db.Set<Transaction>().Include(t => t.AllLines).SingleOrDefaultAsync(t => t.Id == transactionId, ct);
        if (transaction is null || transaction.IsWaiting || transaction.IsTransfer || transaction.Lines.Count() != 1 || transaction.PayeeId is not { } payeeId)
            return;
        var payee = await db.Set<Payee>().SingleAsync(p => p.Id == payeeId, ct);
        var category = categoryId ?? transaction.Lines.Single().CategoryId;
        var notes = transaction.Notes;
        transaction.Unconfirm();
        await ConfirmAsync([new ConfirmLine(transactionId, payee.Name, category, bankName, Notes: notes)], now, ct);
    }

    internal static string CleanBankName(string? name)
    {
        var cleaned = (name ?? "").Trim().ToUpperInvariant();
        return cleaned.Length <= PayeeBankName.MaxLength ? cleaned : cleaned[..PayeeBankName.MaxLength];
    }
}
