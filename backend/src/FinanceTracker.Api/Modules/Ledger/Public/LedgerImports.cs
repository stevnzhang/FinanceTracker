using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>An account a file can be imported into</summary>
public sealed record ImportTarget(Guid Id, string Name, bool CanImport);

/// <summary>One row of a bank file; the caller picks the id so it can keep a record of it</summary>
public sealed record ImportedLine(Guid TransactionId, DateOnly Date, decimal Amount);

/// <summary>
/// What the Ingestion module may ask of the ledger. Nothing here saves: the caller saves, so an import
/// is one database transaction
/// </summary>
public sealed class LedgerImports(AppDbContext db)
{
    public async Task<ImportTarget?> FindTargetAsync(Guid accountId, CancellationToken ct)
    {
        var account = await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == accountId, ct);
        return account is null ? null : ToTarget(account);
    }

    /// <summary>Active accounts tracked by transactions, by name</summary>
    public async Task<IReadOnlyList<ImportTarget>> ListTargetsAsync(CancellationToken ct) =>
        (await db.Set<Account>()
            .Where(a => a.ArchivedAt == null && a.TrackedBy == TrackedBy.Transactions)
            .OrderBy(a => a.Name)
            .ToListAsync(ct))
        .Select(ToTarget)
        .ToList();

    /// <summary>Adds the lines as waiting transactions, each at the end of its day in the order given</summary>
    public async Task AddWaitingAsync(Guid accountId, IReadOnlyList<ImportedLine> lines, CancellationToken ct)
    {
        var account = await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == accountId, ct)
            ?? throw new LedgerRuleException("accountId", "That account doesn't exist");

        var dates = lines.Select(l => l.Date).Distinct().ToList();
        var next = (await db.Set<Transaction>()
                .Where(t => dates.Contains(t.Date))
                .GroupBy(t => t.Date)
                .Select(g => new { Date = g.Key, Last = g.Max(t => t.DayOrder) })
                .ToListAsync(ct))
            .ToDictionary(x => x.Date, x => x.Last + 1);
        foreach (var added in db.ChangeTracker.Entries<Transaction>().Where(e => e.State == EntityState.Added).Select(e => e.Entity))
            next[added.Date] = Math.Max(next.GetValueOrDefault(added.Date), added.DayOrder + 1);

        foreach (var line in lines)
        {
            var order = next.GetValueOrDefault(line.Date);
            next[line.Date] = order + 1;
            db.Add(Transaction.CreateImported(line.TransactionId, account, line.Date, line.Amount, order));
        }
    }

    /// <summary>Removes the transactions with their lines, whatever was edited since; ones already removed are skipped</summary>
    public async Task RemoveImportedAsync(IReadOnlyCollection<Guid> transactionIds, DateTimeOffset now, CancellationToken ct)
    {
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => transactionIds.Contains(t.Id))
            .ToListAsync(ct);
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

    private static ImportTarget ToTarget(Account account) =>
        new(account.Id, account.Name, account.TrackedBy == TrackedBy.Transactions && account.ArchivedAt is null);
}
