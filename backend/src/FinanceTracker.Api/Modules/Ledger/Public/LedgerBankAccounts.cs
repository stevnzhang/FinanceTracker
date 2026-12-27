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

    /// <summary>Your open credit cards tracked by transactions</summary>
    public async Task<HashSet<Guid>> CardIdsAsync(CancellationToken ct) =>
        (await db.Set<Account>()
            .Where(a => a.ArchivedAt == null && a.TrackedBy == TrackedBy.Transactions && a.Type == AccountType.CreditCard)
            .Select(a => a.Id).ToListAsync(ct)).ToHashSet();

    /// <summary>The date of the account's newest transaction, its opening balance aside</summary>
    public async Task<DateOnly?> NewestDateAsync(Guid accountId, CancellationToken ct)
    {
        var categories = await LedgerQueries.CategoriesAsync(db);
        var opening = categories.Values.Single(c => c.Role == CategoryRole.OpeningBalance).Id;
        return await db.Set<Transaction>()
            .Where(t => t.AccountId == accountId && !t.AllLines.Any(l => l.CategoryId == opening))
            .MaxAsync(t => (DateOnly?)t.Date, ct);
    }

    /// <summary>Keeps the bank's number as the account's balance, or with none goes back to what its transactions add up to</summary>
    public async Task SetBalanceAsync(Guid accountId, decimal? balance, CancellationToken ct)
    {
        if (await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == accountId, ct) is { } account)
            account.SetBankBalance(balance);
    }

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
