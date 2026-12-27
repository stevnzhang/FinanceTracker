using System.Text.RegularExpressions;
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

    // Money moved between accounts must not count as spending, so these wait for you
    [GeneratedRegex(@"ZELLE|VENMO|TRANSFER|\bCHECK\b|PAYMENT THANK YOU", RegexOptions.IgnoreCase)]
    private static partial Regex MovesMoney();

    private static bool LooksLikeTransfer(PlaidTransaction t) =>
        t.PersonalFinanceCategory?.Primary is "TRANSFER_IN" or "TRANSFER_OUT" or "LOAN_PAYMENTS" || MovesMoney().IsMatch(DescriptionOf(t));

    /// <summary>
    /// Confirms the batch's ordinary charges so they count at once, under the payee's usual category or Misc, and marks them to be looked at.
    /// Transfers, possible duplicates and money in from someone new wait; a new payee takes the bank's merchant name
    /// </summary>
    private async Task CountAsync(Guid accountId, Guid batchId, List<PlaidTransaction> posted, CancellationToken ct)
    {
        var waits = posted.Where(LooksLikeTransfer).Select(t => t.TransactionId).ToHashSet();
        var records = await db.Set<ImportRecord>()
            .Where(r => r.BatchId == batchId && r.Outcome == ImportOutcome.Added && r.TransactionId != null)
            .ToListAsync(ct);
        var payees = await inbox.PayeesAsync(ct);
        var categories = await inbox.CategoriesAsync(ct);
        var active = await inbox.ActiveAccountIdsAsync(ct);
        var misc = categories.FirstOrDefault(c => c.Name == "Misc" && !c.IsIncome);

        var merchants = posted.ToDictionary(t => t.TransactionId, t => t.MerchantName?.Trim());

        var lines = new List<ConfirmLine>();
        foreach (var record in records.Where(r => !waits.Contains(r.ExternalId!)))
        {
            var suggestion = Matching.Suggest(record.CleanedDescription, record.BankCategory, payees, categories, accountId, active);
            // The bank's merchant name is tidier than its text, and may already be one of your payees
            if (suggestion.IsNewPayee && merchants[record.ExternalId!] is { Length: > 0 } merchant)
            {
                var named = Matching.Suggest(Descriptions.Clean(merchant), record.BankCategory, payees, categories, accountId, active);
                suggestion = named.IsNewPayee ? named with { PayeeName = merchant.Length <= 60 ? merchant : merchant[..60].Trim() } : named;
            }
            var category = suggestion.CategoryId ?? (record.Amount < 0 ? misc?.Id : null);
            if (suggestion.TransferAccountId is not null || category is null)
                continue;
            lines.Add(new ConfirmLine(record.TransactionId!.Value, suggestion.PayeeName, category,
                Descriptions.LearnedName(record.CleanedDescription), Teaches: false));
            record.NeedsReview = true;
        }
        if (lines.Count > 0)
            await inbox.ConfirmAsync(lines, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
    }
}
