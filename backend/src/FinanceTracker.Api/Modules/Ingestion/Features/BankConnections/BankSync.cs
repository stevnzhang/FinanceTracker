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

/// <summary>Brings a bank's posted charges into the Inbox as an import, and keeps its pending ones aside</summary>
internal sealed partial class BankSync(
    AppDbContext db, PlaidClient plaid, IDataProtectionProvider protection, LedgerImports ledger, LedgerInbox inbox,
    LedgerMerges merges, LedgerBankAccounts banks, MergeFinder finder, BankSyncGate gate, TimeProvider clock, ILogger<BankSync> logger)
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
            var ids = accounts.Select(a => a.Id).ToList();
            foreach (var account in accounts)
                account.DeletedAt = now;
            foreach (var pending in await db.Set<BankPending>().Where(p => ids.Contains(p.BankAccountId)).ToListAsync(ct))
                pending.DeletedAt = now;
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

        await RemoveAsync(pages.SelectMany(p => p.Removed).Select(r => r.TransactionId).ToList(), ct);
        var after = accounts.ToDictionary(a => a.PlaidAccountId, a => a.SyncAfter);
        var changed = pages.SelectMany(p => p.Added.Concat(p.Modified))
            .Where(t => targets.ContainsKey(t.AccountId) && !(DateOf(t) <= after[t.AccountId]))
            .GroupBy(t => t.TransactionId).Select(g => g.Last()).ToList();
        await SavePendingAsync(changed.Where(t => t.Pending).ToList(), targets, ct);
        await SavePostedAsync(connection, changed.Where(t => !t.Pending).ToList(), targets, ct);

        db.ChangeSource = "Sync";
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

    /// <summary>A pending charge that is gone just goes; a posted one goes too if still waiting, and is asked about if you confirmed it</summary>
    private async Task RemoveAsync(List<string> externalIds, CancellationToken ct)
    {
        if (externalIds.Count == 0)
            return;
        foreach (var pending in await db.Set<BankPending>().Where(p => externalIds.Contains(p.ExternalId)).ToListAsync(ct))
            pending.DeletedAt = clock.GetUtcNow();

        var records = await LiveAsync(externalIds, ct);
        var states = (await inbox.DescribeAsync(records.Where(r => r.TransactionId != null).Select(r => r.TransactionId!.Value).ToList(), ct))
            .ToDictionary(s => s.Id, s => s.IsWaiting);
        var waiting = states.Where(s => s.Value).Select(s => s.Key).ToList();
        if (waiting.Count > 0)
            await ledger.RemoveImportedAsync(waiting, clock.GetUtcNow(), ct);
        foreach (var record in records.Where(r => r.TransactionId != null && states.TryGetValue(r.TransactionId.Value, out var w) && !w))
            record.BankChange = BankChange.Removed;
        await db.SaveChangesAsync(ct);
    }

    private async Task SavePendingAsync(
        List<PlaidTransaction> pending, Dictionary<string, (Guid BankAccountId, ImportTarget Account)> targets, CancellationToken ct)
    {
        var ids = pending.Select(t => t.TransactionId).ToList();
        var saved = await db.Set<BankPending>().IgnoreQueryFilters().Where(p => ids.Contains(p.ExternalId)).ToDictionaryAsync(p => p.ExternalId, ct);
        foreach (var t in pending)
        {
            if (!saved.TryGetValue(t.TransactionId, out var row))
            {
                row = new BankPending { Id = Guid.CreateVersion7(), ExternalId = t.TransactionId, Description = "" };
                db.Add(row);
            }
            row.BankAccountId = targets[t.AccountId].BankAccountId;
            row.Date = DateOf(t);
            row.Amount = -t.Amount;
            row.Description = DescriptionOf(t);
            row.DeletedAt = null;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SavePostedAsync(
        BankConnection connection, List<PlaidTransaction> posted, Dictionary<string, (Guid BankAccountId, ImportTarget Account)> targets, CancellationToken ct)
    {
        var known = (await LiveAsync(posted.Select(t => t.TransactionId).ToList(), ct)).ToLookup(r => r.ExternalId!);
        foreach (var t in posted)
            foreach (var record in known[t.TransactionId].Where(r => r.TransactionId != null))
            {
                // Compared with what the bank said before, so a date or amount you changed stays unless the bank's changed too
                var (date, amount) = (DateOf(t), -t.Amount);
                if (date == record.Date && amount == (record.BankNewAmount ?? record.Amount))
                    continue;
                if (!await ledger.TakeBankChangeAsync(record.TransactionId!.Value, date, amount, ct))
                    record.BankChange = BankChange.Amount;
                record.BankNewAmount = amount;
                await db.SaveChangesAsync(ct);
            }

        foreach (var group in posted.Where(t => !known.Contains(t.TransactionId)).GroupBy(t => t.AccountId))
        {
            var account = targets[group.Key].Account;
            var rows = group.OrderByDescending(DateOf)
                .Select((t, i) => (t.TransactionId, Merchant: MerchantOf(t), Row: new ParsedRow(i + 1, DateOf(t), -t.Amount, DescriptionOf(t), System.Text.Json.JsonSerializer.Serialize(t))))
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
    }

    private async Task<List<ImportRecord>> LiveAsync(List<string> externalIds, CancellationToken ct) =>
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
