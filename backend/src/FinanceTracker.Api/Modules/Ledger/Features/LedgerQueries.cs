using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features;

/// <summary>Lookups that several ledger features share</summary>
internal static class LedgerQueries
{
    /// <summary>The whole category list, which stays small</summary>
    public static Task<Dictionary<Guid, Category>> CategoriesAsync(AppDbContext db) =>
        db.Set<Category>().ToDictionaryAsync(c => c.Id);

    public static Task<Category> BuiltInCategoryAsync(AppDbContext db, CategoryRole role) =>
        db.Set<Category>().SingleAsync(c => c.Role == role);

    /// <summary>What rules and bulk changes may touch: not a transfer, opening balance, adjustment, waiting import or anything in an archived account</summary>
    public static IQueryable<Transaction> Charges(AppDbContext db)
    {
        var builtIn = db.Set<Category>().Where(c => c.Role != null).Select(c => (Guid?)c.Id);
        var open = db.Set<Account>().Where(a => a.ArchivedAt == null).Select(a => a.Id);
        return db.Set<Transaction>()
            .Where(t => !t.IsWaiting && t.TransferGroupId == null && open.Contains(t.AccountId))
            .Where(t => !t.AllLines.Any(l => builtIn.Contains(l.CategoryId)));
    }

    /// <summary>Each tag must be one that isn't deleted, or one the record already has</summary>
    public static async Task RefuseUnknownTagsAsync(AppDbContext db, IEnumerable<Guid>? wanted, IEnumerable<Guid> already)
    {
        var added = (wanted ?? []).Except(already).ToList();
        if (added.Count > 0 && await db.Set<Tag>().CountAsync(t => added.Contains(t.Id)) != added.Count)
            throw new LedgerRuleException("tagIds", "That tag doesn't exist");
    }

    /// <summary>For undoing something done earlier: an account archived since keeps its transactions, and so its zero balance</summary>
    public static async Task RefuseArchivedAsync(AppDbContext db, IEnumerable<Transaction> transactions, CancellationToken ct)
    {
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, ct);
        foreach (var transaction in transactions)
            transaction.CheckCurrentAccount(accounts[transaction.AccountId]);
    }

    /// <summary>What each account is called on screen, deleted ones included: its name, with the last 4 digits when another account has the same name</summary>
    public static async Task<Dictionary<Guid, string>> AccountLabelsAsync(AppDbContext db, CancellationToken ct = default)
    {
        var accounts = await db.Set<Account>().IgnoreQueryFilters()
            .Select(a => new { a.Id, a.Name, a.LastFour, Deleted = a.DeletedAt != null }).ToListAsync(ct);
        var shared = accounts.Where(a => !a.Deleted).GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return accounts.ToDictionary(a => a.Id,
            a => !a.Deleted && a.LastFour is not null && shared.Contains(a.Name) ? $"{a.Name} ••{a.LastFour}" : a.Name);
    }

    /// <summary>The place at the end of a day, across all accounts</summary>
    public static async Task<int> NextDayOrderAsync(AppDbContext db, DateOnly date) =>
        (await db.Set<Transaction>().Where(t => t.Date == date).MaxAsync(t => (int?)t.DayOrder) ?? -1) + 1;

    /// <summary>Like NextDayOrderAsync, but counts changes made before saving too, so entries put on one day keep the order they were made in</summary>
    public static async Task<int> NextDayOrderWithPendingAsync(AppDbContext db, DateOnly date) =>
        (await NextDayOrdersWithPendingAsync(db, [date]))[date];

    /// <summary>The same for many days at once, since looking through the changes made so far is slow when repeated for each day</summary>
    public static async Task<Dictionary<DateOnly, int>> NextDayOrdersWithPendingAsync(AppDbContext db, IReadOnlyCollection<DateOnly> dates)
    {
        var saved = await db.Set<Transaction>().Where(t => dates.Contains(t.Date))
            .GroupBy(t => t.Date).Select(g => new { g.Key, Last = g.Max(t => t.DayOrder) }).ToDictionaryAsync(g => g.Key, g => g.Last);
        var pending = db.ChangeTracker.Entries<Transaction>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .GroupBy(e => e.Entity.Date).ToDictionary(g => g.Key, g => g.Max(e => e.Entity.DayOrder));
        return dates.Distinct().ToDictionary(d => d, d => Math.Max(saved.GetValueOrDefault(d, -1), pending.GetValueOrDefault(d, -1)) + 1);
    }

    public static Task<Transaction?> FindTransactionAsync(AppDbContext db, Guid id) =>
        db.Set<Transaction>().Include(t => t.AllLines).SingleOrDefaultAsync(t => t.Id == id && !t.IsWaiting);

    /// <summary>What the Inbox lists: imports not reviewed yet, and synced charges that count but have no category</summary>
    public static IQueryable<Transaction> NeedingReview(AppDbContext db) =>
        db.Set<Transaction>().Where(t => t.IsWaiting || t.AllLines.Any(l => l.CategoryId == null));

    /// <summary>Synced charges filed under a transfer category without saying which account the other side is in</summary>
    public static IQueryable<Transaction> OneSidedTransfers(AppDbContext db)
    {
        var filed = db.Set<Category>().Where(c => c.Kind == CategoryKind.Transfer && c.Role == null).Select(c => (Guid?)c.Id);
        return db.Set<Transaction>().Where(t => !t.IsWaiting && t.BankName != null && t.TransferGroupId == null
            && t.AllLines.Count() == 1 && t.AllLines.All(l => filed.Contains(l.CategoryId)));
    }

    /// <summary>Transactions including deleted ones but not imports waiting for review, with every line, for undoing a delete</summary>
    public static Task<List<Transaction>> WithDeletedAsync(AppDbContext db, System.Linq.Expressions.Expression<Func<Transaction, bool>> where) =>
        db.Set<Transaction>().IgnoreQueryFilters().Include(t => t.AllLines).Where(t => !t.IsWaiting).Where(where).ToListAsync();

    /// <summary>Puts restored transactions back in their old place among the rest of their day</summary>
    public static async Task PutBackAsync(AppDbContext db, IReadOnlyList<Transaction> restored)
    {
        var date = restored[0].Date;
        var day = (await db.Set<Transaction>().Where(t => t.Date == date).ToListAsync()).Union(restored).ToList();
        Transaction.PutBack(day, restored);
    }

    /// <summary>Gives the account its side of a transfer that has only the other one, right after it in its day</summary>
    public static async Task<Transaction> AddOtherSideAsync(AppDbContext db, Transaction side, Account account)
    {
        var added = side.OtherSide(account, (await db.Set<Account>().FindAsync(side.AccountId))!,
            await BuiltInCategoryAsync(db, CategoryRole.Transfer), await NextDayOrderWithPendingAsync(db, side.Date));
        db.Add(added);
        // The local view holds what the database has plus what this change added
        await db.Set<Transaction>().Where(t => t.Date == side.Date).LoadAsync();
        var day = db.Set<Transaction>().Local.Where(t => t.Date == side.Date && t.DeletedAt == null).ToList();
        Transaction.Move(day, [added], side.Date, null, side.Id);
        return added;
    }

    /// <summary>A transfer's side without a bank record of its own is pending while the side with one is</summary>
    public static async Task SetOtherSidePendingAsync(AppDbContext db, IReadOnlyCollection<Transaction> sides, CancellationToken ct)
    {
        var pending = sides.Where(t => t.TransferGroupId != null).ToDictionary(t => t.Id, t => (Group: t.TransferGroupId!.Value, t.IsPending));
        var groups = pending.Values.Select(p => p.Group).ToList();
        if (groups.Count == 0)
            return;
        foreach (var other in await db.Set<Transaction>().IgnoreQueryFilters()
            .Where(t => t.TransferGroupId != null && groups.Contains(t.TransferGroupId.Value) && !t.FromBank).ToListAsync(ct))
            if (!pending.ContainsKey(other.Id))
                other.SetPending(pending.Values.First(p => p.Group == other.TransferGroupId).IsPending);
    }

    /// <summary>The opening balance of each listed account that has one</summary>
    public static async Task<Dictionary<Guid, Transaction>> OpeningBalancesAsync(AppDbContext db, IReadOnlyCollection<Guid> accountIds)
    {
        var opening = await BuiltInCategoryAsync(db, CategoryRole.OpeningBalance);
        return await db.Set<Transaction>()
            .Include(t => t.AllLines)
            .Where(t => accountIds.Contains(t.AccountId) && t.AllLines.Any(l => l.CategoryId == opening.Id))
            .ToDictionaryAsync(t => t.AccountId);
    }

    /// <summary>The date of each listed account's oldest confirmed transaction besides its opening balance</summary>
    public static async Task<Dictionary<Guid, DateOnly>> OldestTransactionDatesAsync(AppDbContext db, IReadOnlyCollection<Guid> accountIds)
    {
        var opening = await BuiltInCategoryAsync(db, CategoryRole.OpeningBalance);
        return await db.Set<Transaction>()
            .Where(t => accountIds.Contains(t.AccountId) && !t.IsWaiting && !t.AllLines.Any(l => l.CategoryId == opening.Id))
            .GroupBy(t => t.AccountId)
            .Select(g => new { g.Key, Oldest = g.Min(t => t.Date) })
            .ToDictionaryAsync(x => x.Key, x => x.Oldest);
    }

    /// <summary>The listed accounts with any transaction besides their opening balance, including transfers into them</summary>
    public static async Task<HashSet<Guid>> AccountsWithHistoryAsync(AppDbContext db, IReadOnlyCollection<Guid> accountIds)
    {
        var opening = await BuiltInCategoryAsync(db, CategoryRole.OpeningBalance);
        var own = await db.Set<Transaction>()
            .Where(t => accountIds.Contains(t.AccountId) && !t.AllLines.Any(l => l.CategoryId == opening.Id))
            .Select(t => t.AccountId)
            .Distinct()
            .ToListAsync();
        var into = await db.Set<Transaction>()
            .Where(t => t.TransferAccountId != null && accountIds.Contains(t.TransferAccountId.Value))
            .Select(t => t.TransferAccountId!.Value)
            .Distinct()
            .ToListAsync();
        return [.. own, .. into];
    }
}
