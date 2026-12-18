using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>An entry made by hand that no bank record has matched yet</summary>
public sealed record ProvisionalEntry(
    Guid Id, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, Guid? PayeeId, string? PayeeName,
    string? CategoryName, bool IsSplit, string? TransferAccountName);

/// <summary>What a merge changed, so it can be undone</summary>
public sealed record MergeReceipt(Guid EntryId, DateOnly PreviousDate, decimal PreviousAmount, BankNameChange? BankNameChange);

/// <summary>
/// What the Ingestion module may ask of the ledger to merge bank records into entries made by hand. Nothing here saves:
/// the caller saves, so a merge is one database transaction
/// </summary>
public sealed class LedgerMerges(AppDbContext db)
{
    /// <summary>The account's provisional entries dated from one day to another, both included</summary>
    public async Task<IReadOnlyList<ProvisionalEntry>> ProvisionalAsync(Guid accountId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var account = await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null || account.ManualOnly)
            return [];

        var categories = await LedgerQueries.CategoriesAsync(db);
        var entries = (await db.Set<Transaction>().Include(t => t.AllLines)
                .Where(t => t.AccountId == accountId && !t.IsWaiting && !t.FromBank && t.Date >= from && t.Date <= to)
                .ToListAsync(ct))
            .Where(t => t.IsProvisional(categories))
            .OrderBy(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .ToList();

        var payeeIds = entries.Where(t => t.PayeeId != null).Select(t => t.PayeeId!.Value).Distinct().ToList();
        var payees = await db.Set<Payee>().Where(p => payeeIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var otherIds = entries.Where(t => t.TransferAccountId != null).Select(t => t.TransferAccountId!.Value).Distinct().ToList();
        var others = await db.Set<Account>().Where(a => otherIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Name, ct);

        return entries.Select(t =>
        {
            var lines = t.Lines.ToList();
            var single = lines.Count == 1 && !t.IsTransfer;
            return new ProvisionalEntry(
                t.Id, t.AccountId, account.Name, t.Date, t.Amount, t.PayeeId,
                t.PayeeId is { } payee ? payees.GetValueOrDefault(payee) : null,
                single && lines[0].CategoryId is { } category && categories.TryGetValue(category, out var c) ? c.Name : null,
                lines.Count > 1,
                t.TransferAccountId is { } other ? others.GetValueOrDefault(other) : null);
        }).ToList();
    }

    /// <summary>The account of a transaction that is provisional now, else null</summary>
    public async Task<Guid?> ProvisionalAccountAsync(Guid transactionId, CancellationToken ct)
    {
        var entry = await FindAsync(transactionId, ct);
        if (entry is null)
            return null;
        return entry.IsProvisional(await LedgerQueries.CategoriesAsync(db)) ? entry.AccountId : null;
    }

    /// <summary>Takes the bank's date and amount into the entry and teaches its payee the bank name; refused when the entry can't take them</summary>
    public async Task<MergeReceipt> MergeAsync(Guid entryId, DateOnly date, decimal amount, string bankName, CancellationToken ct)
    {
        var entry = await FindAsync(entryId, ct) ?? throw new LedgerRuleException("entryId", "That entry doesn't exist");
        return await ApplyAsync(entry, await LedgerQueries.CategoriesAsync(db), date, amount, bankName, ct);
    }

    /// <summary>Like MergeAsync, but returns null instead of refusing</summary>
    public async Task<MergeReceipt?> TryMergeAsync(Guid entryId, DateOnly date, decimal amount, string bankName, CancellationToken ct)
    {
        var categories = await LedgerQueries.CategoriesAsync(db);
        var entry = await FindAsync(entryId, ct);
        if (entry is null || entry.WhyNotMerge(categories, amount) is not null)
            return null;
        return await ApplyAsync(entry, categories, date, amount, bankName, ct);
    }

    /// <summary>Puts the entry back as it was and, when asked, the bank name too; an entry deleted since is left alone</summary>
    public async Task UnmergeAsync(MergeReceipt receipt, bool revertBankName, DateTimeOffset now, CancellationToken ct)
    {
        if (await FindAsync(receipt.EntryId, ct) is { } entry)
        {
            var account = await db.Set<Account>().SingleAsync(a => a.Id == entry.AccountId, ct);
            entry.UndoMergeBankRecord(account, receipt.PreviousDate, receipt.PreviousAmount, await NextDayOrderAsync(receipt.PreviousDate, ct));
        }

        if (!revertBankName || receipt.BankNameChange is not { } change)
            return;
        var row = await db.Set<PayeeBankName>().SingleOrDefaultAsync(b => b.Name == change.Name, ct);
        if (row is null || row.PayeeId != change.PayeeId)
            return;
        if (change.PreviousPayeeId is { } previous)
            row.PayeeId = previous;
        else
            row.DeletedAt ??= now;
    }

    private async Task<MergeReceipt> ApplyAsync(
        Transaction entry, IReadOnlyDictionary<Guid, Category> categories, DateOnly date, decimal amount, string bankName, CancellationToken ct)
    {
        var account = await db.Set<Account>().SingleAsync(a => a.Id == entry.AccountId, ct);
        var (previousDate, previousAmount) = entry.MergeBankRecord(account, categories, date, amount, await NextDayOrderAsync(date, ct));
        return new MergeReceipt(entry.Id, previousDate, previousAmount, await LearnAsync(entry.PayeeId, bankName, ct));
    }

    private Task<Transaction?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<Transaction>().Include(t => t.AllLines).SingleOrDefaultAsync(t => t.Id == id && !t.IsWaiting, ct);

    // Merges made before saving take places too, so entries moved to one day keep the order they were merged in
    private async Task<int> NextDayOrderAsync(DateOnly date, CancellationToken ct)
    {
        var saved = await LedgerQueries.NextDayOrderAsync(db, date);
        var pending = db.ChangeTracker.Entries<Transaction>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified && e.Entity.Date == date)
            .Select(e => e.Entity.DayOrder + 1);
        return Math.Max(saved, pending.DefaultIfEmpty(0).Max());
    }

    /// <summary>Saves the bank name on the entry's payee, taking it from another payee if needed; nothing for an entry without a payee</summary>
    private async Task<BankNameChange?> LearnAsync(Guid? payeeId, string bankName, CancellationToken ct)
    {
        var name = LedgerInbox.CleanBankName(bankName);
        if (payeeId is not { } id || name.Length == 0)
            return null;
        var payee = await db.Set<Payee>().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (payee is null || payee.IsArchived)
            return null;

        var row = db.Set<PayeeBankName>().Local.FirstOrDefault(b => b.Name == name && b.DeletedAt == null)
            ?? await db.Set<PayeeBankName>().SingleOrDefaultAsync(b => b.Name == name, ct);
        if (row is null)
        {
            db.Add(new PayeeBankName { Id = Guid.CreateVersion7(), PayeeId = id, Name = name });
            return new BankNameChange(name, id, null);
        }
        if (row.PayeeId == id)
            return null;

        var previous = row.PayeeId;
        row.PayeeId = id;
        return new BankNameChange(name, id, previous);
    }
}
