using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>An account a file can be imported into</summary>
public sealed record ImportTarget(Guid Id, string Name, bool CanImport, bool IsArchived = false);

/// <summary>One row of a bank file, or of a connected bank when it has a bank name; the caller picks the id so it can keep a record of it</summary>
public sealed record ImportedLine(Guid TransactionId, DateOnly Date, decimal Amount, string? BankName = null);

/// <summary>A pending charge the app filed and you haven't changed or reviewed</summary>
public sealed record FiledPending(Guid Id, Guid AccountId, DateOnly Date, decimal Amount, IgnoredFrom Ignored);

/// <summary>
/// What the Ingestion module may ask of the ledger. Nothing here saves: the caller saves, so an import
/// is one database transaction
/// </summary>
public sealed class LedgerImports(AppDbContext db)
{
    public async Task<ImportTarget?> FindTargetAsync(Guid accountId, CancellationToken ct)
    {
        var account = await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == accountId, ct);
        return account is null ? null : ToTarget(account, await LedgerQueries.AccountLabelsAsync(db, ct));
    }

    /// <summary>Active accounts tracked by transactions, in the order you gave them</summary>
    public async Task<IReadOnlyList<ImportTarget>> ListTargetsAsync(CancellationToken ct)
    {
        var labels = await LedgerQueries.AccountLabelsAsync(db, ct);
        return (await db.Set<Account>()
                .Where(a => a.ArchivedAt == null && a.TrackedBy == TrackedBy.Transactions)
                .OrderBy(a => a.SortOrder).ThenBy(a => a.Name)
                .ToListAsync(ct))
            .Select(a => ToTarget(a, labels))
            .ToList();
    }

    /// <summary>Adds the lines as waiting transactions, each at the end of its day in the order given</summary>
    public async Task AddWaitingAsync(Guid accountId, IReadOnlyList<ImportedLine> lines, CancellationToken ct)
    {
        var account = await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == accountId, ct)
            ?? throw new LedgerRuleException("accountId", "That account doesn't exist");

        var next = await LedgerQueries.NextDayOrdersWithPendingAsync(db, lines.Select(l => l.Date).Distinct().ToList());
        foreach (var line in lines)
            db.Add(Transaction.CreateImported(line.TransactionId, account, line.Date, line.Amount, next[line.Date]++,
                line.BankName is null ? null : LedgerInbox.CleanBankName(line.BankName)));
    }

    /// <summary>Removes the transactions with their lines, whatever was edited since; ones already removed are skipped, and one in an archived account refuses them all</summary>
    public async Task RemoveImportedAsync(IReadOnlyCollection<Guid> transactionIds, DateTimeOffset now, CancellationToken ct)
    {
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => transactionIds.Contains(t.Id))
            .ToListAsync(ct);
        await LedgerQueries.RefuseArchivedAsync(db, transactions, ct);
        foreach (var transaction in transactions)
            transaction.Remove(now);
    }

    /// <summary>Undoes the removal made at that time and puts the transactions back in their old place in their day; ones deleted another time stay deleted</summary>
    public async Task RestoreImportedAsync(IReadOnlyCollection<Guid> transactionIds, DateTimeOffset removedAt, CancellationToken ct)
    {
        var removed = await db.Set<Transaction>().IgnoreQueryFilters().Include(t => t.AllLines)
            .Where(t => transactionIds.Contains(t.Id) && t.DeletedAt == removedAt)
            .ToListAsync(ct);
        var accountIds = removed.Select(t => t.AccountId).Distinct().ToList();
        var accounts = await db.Set<Account>().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var categories = await LedgerQueries.CategoriesAsync(db);
        foreach (var transaction in removed)
            transaction.Restore(accounts[transaction.AccountId], categories);

        foreach (var day in removed.GroupBy(t => t.Date))
            await LedgerQueries.PutBackAsync(db, day.ToList());
    }

    /// <summary>Applies the bank's new date and amount; false when the amount couldn't be applied. Gone or archived ones are left alone</summary>
    public async Task<bool> TakeBankChangeAsync(Guid transactionId, DateOnly date, decimal amount, CancellationToken ct)
    {
        var transaction = await db.Set<Transaction>().Include(t => t.AllLines).SingleOrDefaultAsync(t => t.Id == transactionId, ct);
        if (transaction is null)
            return true;
        var account = await db.Set<Account>().SingleAsync(a => a.Id == transaction.AccountId, ct);
        if (account.ArchivedAt is not null)
            return false;
        return transaction.TakeBankChange(account, date, amount, await LedgerQueries.NextDayOrderWithPendingAsync(db, date));
    }

    /// <summary>Those of the transactions the bank hasn't posted yet</summary>
    public async Task<HashSet<Guid>> PendingAsync(IReadOnlyCollection<Guid> transactionIds, CancellationToken ct) =>
        await db.Set<Transaction>().Where(t => transactionIds.Contains(t.Id) && t.IsPending).Select(t => t.Id).ToHashSetAsync(ct);

    /// <summary>What the bank hasn't posted yet in these accounts</summary>
    public async Task<List<Guid>> PendingInAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken ct) =>
        await db.Set<Transaction>().Where(t => accountIds.Contains(t.AccountId) && t.IsPending).Select(t => t.Id).ToListAsync(ct);

    /// <summary>Notes which are pending and which are posted, also on ones you deleted, so an undo brings them back right</summary>
    public async Task SetPendingAsync(IReadOnlyDictionary<Guid, bool> pending, CancellationToken ct)
    {
        var transactions = await db.Set<Transaction>().IgnoreQueryFilters().Where(t => pending.Keys.Contains(t.Id)).ToListAsync(ct);
        foreach (var transaction in transactions)
            transaction.SetPending(pending[transaction.Id]);
        await LedgerQueries.SetOtherSidePendingAsync(db, transactions, ct);
    }

    /// <summary>Those of the transactions that are pending and still as the app filed them, apart from how they are ignored</summary>
    public Task<List<FiledPending>> FiledPendingAsync(IReadOnlyCollection<Guid> transactionIds, CancellationToken ct) =>
        db.Set<Transaction>()
            .Where(t => transactionIds.Contains(t.Id) && t.IsPending && !t.IsWaiting && t.TransferGroupId == null && t.Review == ReviewStatus.Unreviewed)
            .Select(t => new FiledPending(t.Id, t.AccountId, t.Date, t.Amount, t.Ignored)).ToListAsync(ct);

    /// <summary>Puts filed charges back to waiting without the tags their rules gave them, so the sync files them again</summary>
    public async Task ArriveAgainAsync(IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> ruleTags, CancellationToken ct)
    {
        foreach (var transaction in await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ruleTags.Keys.Contains(t.Id)).ToListAsync(ct))
            transaction.ArriveAgain(ruleTags[transaction.Id]);
    }

    private static ImportTarget ToTarget(Account account, Dictionary<Guid, string> labels) =>
        new(account.Id, labels[account.Id], account.TrackedBy == TrackedBy.Transactions && account.ArchivedAt is null, account.ArchivedAt is not null);
}
