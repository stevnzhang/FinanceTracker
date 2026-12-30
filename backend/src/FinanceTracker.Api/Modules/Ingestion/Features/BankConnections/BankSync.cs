using System.Security.Cryptography;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Api.Platform.Live;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;

/// <summary>One sync runs at a time, so two can't add the same rows</summary>
public sealed class BankSyncGate : SemaphoreSlim
{
    public BankSyncGate() : base(1, 1) { }
}

/// <summary>Brings in a bank's balances and charges, which count at once; a pending one becomes its posted one</summary>
internal sealed partial class BankSync(
    AppDbContext db, PlaidClient plaid, IDataProtectionProvider protection, LedgerImports ledger, LedgerInbox inbox,
    LedgerMerges merges, LedgerRules ledgerRules, LedgerBankAccounts banks, MergeFinder finder, BankSyncGate gate, TimeProvider clock, ILogger<BankSync> logger)
{
    public static IDataProtector Protector(IDataProtectionProvider protection) => protection.CreateProtector("Plaid.AccessToken");

    /// <summary>Syncs the connections given, or all of them; a failure is kept on its connection</summary>
    public async Task RunAsync(IReadOnlyCollection<Guid>? only, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            var ids = await db.Set<BankConnection>().Where(c => only == null || only.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
            foreach (var id in ids)
            {
                db.ChangeTracker.Clear();
                try
                {
                    await SyncAsync(id, ct);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    // Only a rule's own message, since a database one can quote amounts
                    logger.LogWarning("Bank sync failed: {Error} {Why}", error.GetType().Name, error.GetType().Name == "LedgerRuleException" ? error.Message : "");
                    db.ChangeTracker.Clear();
                    var connection = await db.Set<BankConnection>().SingleAsync(c => c.Id == id, ct);
                    connection.Problem = error is PlaidException plaidError ? plaidError.Code ?? plaidError.Message
                        : error.GetType().Name == "LedgerRuleException" ? $"Sync failed: {error.Message}" : "Sync failed";
                    await db.SaveChangesAsync(ct);
                }
            }
        }
        finally
        {
            db.ChangeSource = "Manual";
            gate.Release();
        }
    }

    /// <summary>Ends the access at Plaid, then forgets the connection; false when there is none</summary>
    public async Task<bool> DisconnectAsync(Guid connectionId, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (await db.Set<BankConnection>().SingleOrDefaultAsync(c => c.Id == connectionId, ct) is not { } connection)
                return false;
            string? token = null;
            try
            {
                token = Protector(protection).Unprotect(connection.ProtectedAccessToken);
            }
            catch (CryptographicException)
            {
                // The key is lost, as after a restore on another PC, so nobody can use the token or end its access from here
            }
            if (token is not null)
                await plaid.RemoveAsync(token, ct);

            var now = clock.GetUtcNow();
            connection.ProtectedAccessToken = "";
            connection.DeletedAt = now;
            var accounts = await db.Set<BankAccount>().Where(a => a.ConnectionId == connectionId).ToListAsync(ct);
            foreach (var account in accounts)
            {
                account.DeletedAt = now;
                if (account.AccountId is { } mine)
                    await banks.SetBalanceAsync(mine, null, ct);
            }
            await RemovePendingAsync(accounts.Select(a => a.AccountId).OfType<Guid>().ToList(), CancellationToken.None);
            // Plaid's side is done, so a closed page must not stop this from being saved
            await db.SaveChangesAsync(CancellationToken.None);
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task SyncAsync(Guid connectionId, CancellationToken ct)
    {
        db.ChangeSource = "Sync";
        var connection = await db.Set<BankConnection>().SingleAsync(c => c.Id == connectionId, ct);
        var token = Protector(protection).Unprotect(connection.ProtectedAccessToken);

        var found = await plaid.AccountsAsync(token, ct);
        var accounts = await SaveAccountsAsync(connection, found, ct);
        var undecided = accounts.Where(a => !a.Decided).ToList();
        if (undecided.Count == 0 && accounts.All(a => a.AccountId == null))
        {
            connection.Problem = null;
            await db.SaveChangesAsync(ct);
            return;
        }

        var pages = new List<PlaidPage>();
        // A bank account still to be given one of yours needs its history from the start
        var cursor = undecided.Count > 0 ? null : connection.Cursor;
        do
        {
            pages.Add(await plaid.SyncAsync(token, cursor, ct));
            cursor = pages[^1].NextCursor;
        }
        while (pages[^1].HasMore);
        // Until Plaid has all the history, the next check asks again rather than waiting a day
        var complete = cursor.Length > 0 && pages[^1].TransactionsUpdateStatus is null or "HISTORICAL_UPDATE_COMPLETE";

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ImportEndpoints.ImportLock})", ct);

        await GiveAccountsAsync(connection, undecided, found, pages, complete, ct);
        var targets = new Dictionary<string, (Guid BankAccountId, ImportTarget Account)>();
        foreach (var account in accounts.Where(a => a.AccountId != null))
            if (await ledger.FindTargetAsync(account.AccountId!.Value, ct) is { CanImport: true } target)
                targets[account.PlaidAccountId] = (account.Id, target);
        db.ChangeSource = "Sync";
        foreach (var account in accounts.Where(a => a.AccountId != null))
            await banks.SetBalanceAsync(account.AccountId!.Value, account.BankBalance, ct);

        var removed = pages.SelectMany(p => p.Removed).Select(r => r.TransactionId).ToHashSet();
        var after = accounts.ToDictionary(a => a.PlaidAccountId, a => a.SyncAfter);
        var changed = pages.SelectMany(p => p.Added.Concat(p.Modified))
            .Where(t => targets.ContainsKey(t.AccountId) && !(DateOf(t) <= after[t.AccountId]))
            .GroupBy(t => t.TransactionId).Select(g => g.Last()).ToList();
        var posted = changed.Where(t => !t.Pending).ToList();
        await PostAsync(posted, removed, targets, ct);
        await RemoveAsync(await LiveAsync(removed, ct), ct);
        // One that is already gone or posted would count next to its posted one
        var replaced = posted.Select(t => t.PendingTransactionId).OfType<string>().Concat(removed).ToHashSet();
        await SaveChargesAsync(connection, changed.Where(t => !t.Pending || !replaced.Contains(t.TransactionId)).ToList(), targets, ct);

        db.ChangeSource = "Sync";
        await SettleAsync(targets.Values.Select(t => t.Account.Id).ToHashSet(), ct);
        connection.Cursor = cursor;
        connection.Problem = null;
        if (complete)
            connection.LastSyncedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task<List<BankAccount>> SaveAccountsAsync(BankConnection connection, List<PlaidAccount> found, CancellationToken ct)
    {
        var saved = await db.Set<BankAccount>().Where(a => a.ConnectionId == connection.Id).ToListAsync(ct);
        foreach (var account in found)
        {
            var row = saved.FirstOrDefault(a => a.PlaidAccountId == account.AccountId);
            if (row is null)
            {
                row = new BankAccount
                {
                    Id = Guid.CreateVersion7(), ConnectionId = connection.Id, PlaidAccountId = account.AccountId, Name = account.Name,
                    Decided = KindOf(account) is null,
                };
                db.Add(row);
                saved.Add(row);
            }
            row.Name = account.Name;
            row.Mask = account.Mask;
            if (KindOf(account) is { } kind && account.Balances?.Current is { } current)
                row.BankBalance = decimal.Round(kind == BankAccountKind.CreditCard ? -current : current, 2, MidpointRounding.AwayFromZero);
        }
        await db.SaveChangesAsync(ct);
        return saved;
    }

    private static DateOnly DateOf(PlaidTransaction t) => t.AuthorizedDate ?? t.Date;
    private static string DescriptionOf(PlaidTransaction t) => Descriptions.Repair(string.IsNullOrWhiteSpace(t.OriginalDescription) ? t.Name : t.OriginalDescription);

    private static string? MerchantOf(PlaidTransaction t) =>
        t.MerchantName?.Trim() is { Length: > 0 } name ? name[..Math.Min(name.Length, Matching.MaxPayeeNameLength)].TrimEnd() : null;

    /// <summary>
    /// Drops what these accounts have pending when their bank goes or is matched again; without its record a later sync can bring it back.
    /// An entry of yours that a pending charge merged into goes back to how you entered it
    /// </summary>
    public async Task RemovePendingAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
    {
        var pending = await ledger.PendingInAsync(accountIds, ct);
        var records = await db.Set<ImportRecord>().Where(r => r.ExternalId != null && r.TransactionId != null && pending.Contains(r.TransactionId.Value)).ToListAsync(ct);
        var merged = records.Where(r => r.Outcome == ImportOutcome.Merged).ToList();
        await RemoveAsync(records.Except(merged).ToList(), ct);
        var open = await inbox.ActiveAccountIdsAsync(ct);
        var unlocked = await ledger.PendingInAsync(accountIds.Where(open.Contains).ToList(), ct);
        foreach (var record in merged.Where(r => unlocked.Contains(r.TransactionId!.Value)))
            await merges.UnmergeAsync(new MergeReceipt(record.TransactionId!.Value, record.PreviousDate!.Value, record.PreviousAmount!.Value, null), false, clock.GetUtcNow(), ct);
        foreach (var record in records)
            record.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// A posted charge takes over its pending one, which keeps what you gave it, so it is no longer one to add or remove.
    /// The bank usually says which one it was; if not, a pending one it removes from the same account for the same amount is it
    /// </summary>
    private async Task PostAsync(
        List<PlaidTransaction> posted, HashSet<string> removed, Dictionary<string, (Guid BankAccountId, ImportTarget Account)> targets, CancellationToken ct)
    {
        var known = (await LiveAsync(posted.Select(t => t.TransactionId).ToList(), ct)).Select(r => r.ExternalId).ToHashSet();
        var arriving = posted.Where(t => !known.Contains(t.TransactionId)).ToList();
        var records = await LiveAsync(arriving.Select(t => t.PendingTransactionId).OfType<string>().Concat(removed).ToHashSet(), ct);
        var pending = await ledger.PendingAsync(records.Select(r => r.TransactionId).OfType<Guid>().ToList(), ct);
        var batches = records.Select(r => r.BatchId).ToList();
        var accounts = await db.Set<ImportBatch>().Where(b => batches.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.AccountId, ct);
        // Linked ones first, so a guess never takes another charge's pending one
        foreach (var t in arriving.OrderBy(t => t.PendingTransactionId is null))
        {
            var record = t.PendingTransactionId is { } id
                ? records.FirstOrDefault(r => r.ExternalId == id)
                : records.FirstOrDefault(r => removed.Contains(r.ExternalId!) && r.TransactionId is { } mine && pending.Contains(mine)
                    && accounts[r.BatchId] == targets[t.AccountId].Account.Id
                    && (r.BankNewAmount ?? r.Amount) == decimal.Round(-t.Amount, 2, MidpointRounding.AwayFromZero));
            if (record is null)
                continue;
            removed.Remove(record.ExternalId!);
            record.ExternalId = t.TransactionId;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>What the bank removed goes, reviewed or not, with the other side the app made for a transfer; an archived account keeps its own</summary>
    private async Task RemoveAsync(List<ImportRecord> records, CancellationToken ct)
    {
        if (records.Count == 0)
            return;
        var batches = records.Select(r => r.BatchId).ToList();
        var accounts = await db.Set<ImportBatch>().Where(b => batches.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.AccountId, ct);
        var open = await inbox.ActiveAccountIdsAsync(ct);
        var gone = records.Where(r => r.TransactionId != null && open.Contains(accounts[r.BatchId])).Select(r => r.TransactionId!.Value).ToList();
        var now = clock.GetUtcNow();
        await WaitingAgain.PutBackRecordsAsync(db, inbox, await inbox.ReleaseTransfersAsync(gone, now, ct), ct);
        await ledger.RemoveImportedAsync(gone, now, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Gives each synced charge its payee and category, yours first and then the bank's, so it counts. Left waiting: what may repeat
    /// an entry of yours, an unclear transfer you haven't named yet, and money in with no category. A payment from one account that
    /// arrives on a card becomes a transfer without being named, even when the two are at different banks. Your rules then run on
    /// each arriving charge that is no transfer
    /// </summary>
    private async Task SettleAsync(IReadOnlySet<Guid> accountIds, CancellationToken ct)
    {
        var waiting = await inbox.WaitingAsync(ct);
        var ids = waiting.Select(w => w.Id).ToList();
        var records = await db.Set<ImportRecord>()
            .Where(r => r.ExternalId != null && r.TransactionId != null && ids.Contains(r.TransactionId.Value) && r.Outcome == ImportOutcome.Added)
            .Where(r => db.Set<ImportBatch>().Any(b => b.Id == r.BatchId && b.UndoneAt == null))
            .ToDictionaryAsync(r => r.TransactionId!.Value, ct);
        var payees = await inbox.PayeesAsync(ct);
        var categories = await inbox.CategoriesAsync(ct);
        var open = await inbox.ActiveAccountIdsAsync(ct);

        var charges = waiting.Where(w => records.ContainsKey(w.Id)).Select(w => (Charge: w, Record: records[w.Id]))
            .Select(x => (x.Charge, x.Record, Guess: Matching.Suggest(
                x.Record.CleanedDescription, x.Record.BankCategory, payees, categories, x.Charge.AccountId, open, x.Record.MerchantName)))
            .Where(x => x.Guess.PayeeName.Length > 0 && open.Contains(x.Charge.AccountId))
            .ToList();
        var transfers = categories.Where(c => c.IsTransfer).Select(c => c.Id).ToHashSet();
        bool IsTransfer(Suggestion guess) => guess.CategoryId is { } id && transfers.Contains(id);

        // A card payment's two sides, either of which may have been filed by an earlier sync
        var cards = await banks.CardIdsAsync(ct);
        var filed = (await inbox.OneSidedTransfersAsync(ct)).Where(w => open.Contains(w.AccountId)).ToList();
        var unnamed = charges
            .Where(x => x.Guess.TransferAccountId == null)
            .Where(x => IsTransfer(x.Guess) || (x.Guess.CategoryId == null && x.Record.BankCategory is null or PlaidCategories.Transfer))
            .Select(x => x.Charge.Id).Concat(filed.Select(f => f.Id)).ToHashSet();
        var payments = charges
            .Where(x => x.Record.BankCategory == PlaidCategories.Transfer || IsTransfer(x.Guess) || x.Guess.TransferAccountId != null)
            .Select(x => x.Charge).Concat(filed).Where(c => c.Amount < 0 && !cards.Contains(c.AccountId)).ToList();
        var arrivals = waiting.Concat(filed).Where(w => w.Amount > 0 && cards.Contains(w.AccountId)).ToList();
        var otherSide = CardPayments.Pair(payments, arrivals)
            .Where(p => unnamed.Contains(p.Payment.Id) && unnamed.Contains(p.Arrival.Id))
            .SelectMany(p => new[] { (p.Payment.Id, Other: p.Arrival), (p.Arrival.Id, Other: p.Payment) }).ToDictionary(x => x.Id, x => x.Other);

        var book = await ledgerRules.LoadAsync(ct);
        var rows = charges.Where(x => otherSide.ContainsKey(x.Charge.Id) || accountIds.Contains(x.Charge.AccountId))
            .Select(x => otherSide.TryGetValue(x.Charge.Id, out var other)
                ? x with { Guess = x.Guess with { CategoryId = null, TransferAccountId = other.AccountId } } : x)
            .Select(x =>
            {
                // Never on a charge that already counts, whose rules have run
                var (guess, rule) = x.Charge.Arriving
                    ? Matching.WithRules(x.Guess, book, Descriptions.LearnedName(x.Record.CleanedDescription), x.Charge.Amount,
                        x.Charge.AccountId, x.Charge.Date, payees, categories)
                    : (x.Guess, RuleDecision.None);
                return (x.Charge, x.Record, Guess: guess, Rule: rule);
            })
            .Where(x => x.Guess.CategoryId != null || x.Guess.TransferAccountId != null
                || (x.Charge.Amount < 0 && x.Record.BankCategory != PlaidCategories.Transfer))
            .ToList();
        var yours = await finder.FindAsync(rows.Where(x => !x.Record.KeptSeparate)
            .Select(x => new RowToMatch(x.Charge.Id, x.Charge.AccountId, x.Charge.Date, x.Charge.Amount, x.Guess.PayeeId)).ToList(), ct);
        bool MayBeYours(Guid id) => yours.TryGetValue(id, out var entries) && entries.Count > 0;
        var settled = rows.Where(x => !MayBeYours(x.Charge.Id) && !(otherSide.TryGetValue(x.Charge.Id, out var other) && MayBeYours(other.Id))).ToList();

        // Spending and income first, so a refund is never taken as a transfer's other side; one-sided transfers last, so a named one can take them
        var joined = new HashSet<Guid>();
        foreach (var step in settled.GroupBy(x => IsTransfer(x.Guess) ? 2 : x.Guess.TransferAccountId != null ? 1 : 0).OrderBy(g => g.Key))
        {
            var lines = step.Where(x => !joined.Contains(x.Charge.Id))
                .Select(x => new ConfirmLine(x.Charge.Id, x.Guess.PayeeName, x.Guess.CategoryId,
                    Descriptions.LearnedName(x.Record.CleanedDescription), x.Guess.TransferAccountId,
                    Teaches: x.Rule.CategoryId == null && x.Rule.PayeeName == null, Notes: x.Charge.Notes, Ignore: x.Rule.Ignore, TagIds: x.Rule.TagIds))
                .ToList();
            var receipt = await inbox.ConfirmAsync(lines, clock.GetUtcNow(), ct, automatic: true);
            joined.UnionWith(receipt.Transfers.Select(t => t.OtherTransactionId).OfType<Guid>());
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// A pending charge whose amount the bank changed is filed again when your rules decide differently for the new amount,
    /// unless you changed or reviewed it
    /// </summary>
    private async Task RunRulesAgainAsync(IReadOnlyDictionary<Guid, (ImportRecord Record, decimal Before)> changed, CancellationToken ct)
    {
        var charges = await ledger.FiledPendingAsync(changed.Keys.ToList(), ct);
        if (charges.Count == 0)
            return;
        var payees = await inbox.PayeesAsync(ct);
        var categories = await inbox.CategoriesAsync(ct);
        var open = await inbox.ActiveAccountIdsAsync(ct);
        var book = await ledgerRules.LoadAsync(ct);
        var again = new Dictionary<Guid, IReadOnlyList<Guid>>();
        foreach (var c in charges)
        {
            var (record, before) = changed[c.Id];
            var guess = Matching.Suggest(record.CleanedDescription, record.BankCategory, payees, categories, c.AccountId, open, record.MerchantName);
            RuleDecision Decide(decimal amount) =>
                Matching.WithRules(guess, book, Descriptions.LearnedName(record.CleanedDescription), amount, c.AccountId, c.Date, payees, categories).Rule;
            var was = Decide(before);
            if (c.Ignored == was.Ignore && !was.SameAs(Decide(c.Amount)))
                again[c.Id] = was.TagIds ?? [];
        }
        await ledger.ArriveAgainAsync(again, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task SaveChargesAsync(
        BankConnection connection, List<PlaidTransaction> charges, Dictionary<string, (Guid BankAccountId, ImportTarget Account)> targets, CancellationToken ct)
    {
        var known = (await LiveAsync(charges.Select(t => t.TransactionId).ToList(), ct)).ToLookup(r => r.ExternalId!);
        var reamounted = new Dictionary<Guid, (ImportRecord Record, decimal Before)>();
        foreach (var t in charges)
            foreach (var record in known[t.TransactionId].Where(r => r.TransactionId != null))
            {
                // Compared with what the bank said before, so a date or amount you changed stays unless the bank's changed too
                var (date, amount) = (DateOf(t), -t.Amount);
                if (date == record.Date && amount == (record.BankNewAmount ?? record.Amount))
                    continue;
                if (!await ledger.TakeBankChangeAsync(record.TransactionId!.Value, date, amount, ct))
                    record.BankChange = BankChange.Amount;
                else if (record.Outcome == ImportOutcome.Added && amount != (record.BankNewAmount ?? record.Amount))
                    reamounted[record.TransactionId!.Value] = (record, record.BankNewAmount ?? record.Amount);
                record.BankNewAmount = amount;
                await db.SaveChangesAsync(ct);
            }
        await RunRulesAgainAsync(reamounted, ct);

        foreach (var group in charges.Where(t => !known.Contains(t.TransactionId)).GroupBy(t => t.AccountId))
        {
            var account = targets[group.Key].Account;
            var rows = group.OrderByDescending(DateOf)
                .Select((t, i) => (t.TransactionId, Merchant: MerchantOf(t), Row: new ParsedRow(i + 1, DateOf(t), -t.Amount, DescriptionOf(t), System.Text.Json.JsonSerializer.Serialize(t),
                    PlaidCategories.NameFor(t.PersonalFinanceCategory?.Detailed, $"{DescriptionOf(t)} {t.Name} {t.MerchantName}"))))
                .ToList();
            // Only file imports are compared by text; synced rows have the bank's own ids, so two identical coffees both count
            var earlier = await db.Set<ImportRecord>()
                .Where(r => r.Outcome != ImportOutcome.AlreadyImported && r.ExternalId == null)
                .Join(db.Set<ImportBatch>().Where(b => b.AccountId == account.Id && b.UndoneAt == null), r => r.BatchId, b => b.Id, (r, _) => r)
                .Select(r => new EarlierRecord(r.Id, r.Date, r.Amount, r.CleanedDescription))
                .ToListAsync(ct);
            var planned = ImportPlanner.Classify(rows.Select(r => r.Row).ToList(), earlier)
                .Select((p, i) => p with { ExternalId = rows[i].TransactionId, MerchantName = rows[i].Merchant }).ToList();
            var plan = new FilePlan($"{connection.InstitutionName} sync", ImportFileStatus.Ready, null, account, null, null, null, false, planned);

            var batch = new ImportBatch { Id = Guid.CreateVersion7(), AccountId = account.Id, FileName = plan.FileName, RowCount = planned.Count };
            db.ChangeSource = $"Import:{batch.Id}";
            var intoEntries = await ImportEndpoints.EntriesToMergeAsync([plan], finder, ct);
            await ImportEndpoints.AddBatchAsync(plan, batch, intoEntries, ledger, merges, db, ct);
            await db.SaveChangesAsync(ct);
        }

        db.ChangeSource = "Sync";
        var isPending = charges.ToDictionary(t => t.TransactionId, t => t.Pending);
        await ledger.SetPendingAsync((await LiveAsync(isPending.Keys, ct)).Where(r => r.TransactionId != null)
            .GroupBy(r => r.TransactionId!.Value).ToDictionary(g => g.Key, g => isPending[g.First().ExternalId!]), ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<ImportRecord>> LiveAsync(IReadOnlyCollection<string> externalIds, CancellationToken ct) =>
        await db.Set<ImportRecord>()
            .Where(r => r.ExternalId != null && externalIds.Contains(r.ExternalId))
            .Where(r => db.Set<ImportBatch>().Any(b => b.Id == r.BatchId && b.UndoneAt == null))
            .ToListAsync(ct);
}

/// <summary>Checks every 5 minutes for a bank not synced for a day, which also catches up after the PC was off</summary>
internal sealed class BankSyncJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<BankSyncJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var dayAgo = clock.GetUtcNow().AddDays(-1);
                var due = await db.Set<BankConnection>()
                    .Where(c => (c.LastSyncedAt == null || c.LastSyncedAt < dayAgo) && c.Problem != BankConnection.SignInNeeded
                        && db.Set<BankAccount>().Any(a => a.ConnectionId == c.Id && (a.AccountId != null || !a.Decided)))
                    .Select(c => c.Id).ToListAsync(stoppingToken);
                if (due.Count == 0)
                    continue;
                await scope.ServiceProvider.GetRequiredService<BankSync>().RunAsync(due, stoppingToken);
                scope.ServiceProvider.GetRequiredService<LiveUpdates>().Announce(null);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError("Bank sync check failed: {Error}", error.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
