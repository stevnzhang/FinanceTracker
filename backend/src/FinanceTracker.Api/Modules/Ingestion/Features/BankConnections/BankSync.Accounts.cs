using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;

internal sealed partial class BankSync
{
    // Investments and loans have no everyday transactions to bring in, so they are left out from the start
    private static BankAccountKind? KindOf(PlaidAccount bank) => bank.Type switch
    {
        "depository" => bank.Subtype == "checking" ? BankAccountKind.Checking : BankAccountKind.Savings,
        "credit" => BankAccountKind.CreditCard,
        _ => null,
    };

    /// <summary>
    /// Matches each new bank account with yours that has its last 4 digits, or creates one. A new one starts at the bank's balance
    /// less everything posted, so it agrees with the bank once all of it counts
    /// </summary>
    private async Task GiveAccountsAsync(
        BankConnection connection, List<BankAccount> undecided, List<PlaidAccount> found, List<PlaidPage> pages, bool complete, CancellationToken ct)
    {
        foreach (var account in undecided)
        {
            var bank = found.FirstOrDefault(a => a.AccountId == account.PlaidAccountId);
            if (bank is null || KindOf(bank) is not { } kind)
                continue;

            var lastFour = bank.Mask is { Length: 4 } mask && mask.All(char.IsAsciiDigit) ? mask : null;
            var owed = kind == BankAccountKind.CreditCard;
            var mine = lastFour is null ? [] : await banks.FindAsync(lastFour, owed, ct);
            mine = mine.Where(id => !db.Set<BankAccount>().Local.Any(a => a.AccountId == id)
                && !db.Set<BankAccount>().Any(a => a.AccountId == id)).ToList();
            if (mine.Count == 1)
            {
                account.AccountId = mine[0];
                account.SyncAfter = await banks.NewestDateAsync(mine[0], ct);
            }
            else if (complete && bank.Balances?.Current is { } current)
            {
                var posted = pages.SelectMany(p => p.Added).Where(t => t.AccountId == account.PlaidAccountId && !t.Pending).ToList();
                var start = posted.Count > 0 ? posted.Min(DateOf).AddDays(-1) : DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
                var opening = (owed ? -current : current) - posted.Sum(t => -t.Amount);
                account.AccountId = await banks.CreateAsync(
                    bank.Name, kind, connection.InstitutionName, lastFour, decimal.Round(opening, 2), start, ct);
            }
            else
                continue;
            account.Decided = true;
            await db.SaveChangesAsync(ct);
        }
        await db.SaveChangesAsync(ct);
    }
}
