using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>The kinds of bank account that have everyday transactions</summary>
public enum BankAccountKind { Checking, Savings, CreditCard }

/// <summary>What the Ingestion module may ask of the ledger to give a connected bank's accounts one of yours. Nothing here saves</summary>
public sealed class LedgerBankAccounts(AppDbContext db)
{
    /// <summary>Your open accounts tracked by transactions with these last 4 digits, owed like a card or not</summary>
    public async Task<List<Guid>> FindAsync(string lastFour, bool liability, CancellationToken ct)
    {
        var side = liability ? AccountClass.Liability : AccountClass.Asset;
        return await db.Set<Account>()
            .Where(a => a.ArchivedAt == null && a.TrackedBy == TrackedBy.Transactions && a.LastFour == lastFour && a.Class == side)
            .Select(a => a.Id).ToListAsync(ct);
    }

    /// <summary>The date of the account's newest transaction, its opening balance aside</summary>
    public async Task<DateOnly?> NewestDateAsync(Guid accountId, CancellationToken ct)
    {
        var categories = await LedgerQueries.CategoriesAsync(db);
        var opening = categories.Values.Single(c => c.Role == CategoryRole.OpeningBalance).Id;
        return await db.Set<Transaction>()
            .Where(t => t.AccountId == accountId && !t.AllLines.Any(l => l.CategoryId == opening))
            .MaxAsync(t => (DateOnly?)t.Date, ct);
    }

    /// <summary>For each account, what its transactions up to a date add to: those that count, and those still waiting for review</summary>
    public async Task<Dictionary<Guid, (decimal Counted, decimal Waiting)>> TotalsAsync(IReadOnlyCollection<Guid> accountIds, DateOnly asOf, CancellationToken ct) =>
        (await db.Set<Transaction>()
            .Where(t => accountIds.Contains(t.AccountId) && t.Date <= asOf)
            .GroupBy(t => t.AccountId)
            .Select(g => new { g.Key, Counted = g.Sum(t => t.IsWaiting ? 0 : t.Amount), Waiting = g.Sum(t => t.IsWaiting ? t.Amount : 0) })
            .ToListAsync(ct))
        .ToDictionary(x => x.Key, x => (x.Counted, x.Waiting));

    /// <summary>A new account tracked by transactions, last in your order, with its starting balance</summary>
    public async Task<Guid> CreateAsync(
        string name, BankAccountKind kind, string institution, string? lastFour, decimal openingBalance, DateOnly openingDate, CancellationToken ct)
    {
        var type = kind switch
        {
            BankAccountKind.Checking => AccountType.Checking,
            BankAccountKind.Savings => AccountType.Savings,
            _ => AccountType.CreditCard,
        };
        var side = type == AccountType.CreditCard ? AccountClass.Liability : AccountClass.Asset;
        var account = Account.Create(Guid.CreateVersion7(), new AccountDetails(name, type, side, institution,
            type == AccountType.Savings, false, TrackedBy.Transactions, lastFour), Account.SupportedCurrency);
        account.MoveTo((await db.Set<Account>().MaxAsync(a => (int?)a.SortOrder, ct) ?? -1) + 1);
        db.Add(account);
        db.Add(Transaction.CreateOpeningBalance(Guid.CreateVersion7(), account, Account.CheckOpeningBalance(account.TrackedBy, openingBalance, openingDate)!,
            await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.OpeningBalance), await LedgerQueries.NextDayOrderAsync(db, openingDate)));
        await db.SaveChangesAsync(ct);
        return account.Id;
    }
}
