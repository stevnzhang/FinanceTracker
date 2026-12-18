using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>An active payee with the bank names it has learned</summary>
public sealed record InboxPayee(
    Guid Id, string Name, Guid? UsualCategoryId, IReadOnlyList<string> BankNames, Guid? UsualTransferAccountId = null);

/// <summary>An active income or spending category</summary>
public sealed record InboxCategory(Guid Id, string Name, bool IsIncome);

/// <summary>An import waiting for review</summary>
public sealed record WaitingTransaction(Guid Id, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, int DayOrder);

/// <summary>A few words about a transaction, to show next to one waiting</summary>
public sealed record TransactionSummary(Guid Id, DateOnly Date, string AccountName, string? PayeeName, string? CategoryName, bool IsWaiting);

/// <summary>One import being reviewed, with a category or with an account it is a transfer to or from; the bank name is what the payee learns</summary>
public sealed record ConfirmLine(Guid TransactionId, string PayeeName, Guid? CategoryId, string BankName, Guid? TransferAccountId = null);

public sealed record UsualChange(Guid PayeeId, Guid? PreviousCategoryId, Guid? PreviousTransferAccountId = null);

/// <summary>A transfer a review made: the import, its other side (none when that account is tracked by its balance) and whether the review created that side</summary>
public sealed record ConfirmedTransfer(Guid TransactionId, Guid? OtherTransactionId, bool Created);

/// <summary>A bank name now saved on a payee, and the payee that had it before, if any</summary>
public sealed record BankNameChange(string Name, Guid PayeeId, Guid? PreviousPayeeId);

/// <summary>Everything a review changed, so it can be undone</summary>
public sealed record ConfirmReceipt(
    IReadOnlyList<Guid> TransactionIds, IReadOnlyList<Guid> CreatedPayeeIds,
    IReadOnlyList<UsualChange> UsualChanges, IReadOnlyList<BankNameChange> BankNameChanges, IReadOnlyList<ConfirmedTransfer> Transfers);

/// <summary>
/// What the Ingestion module may ask of the ledger to review waiting imports. Nothing here saves: the caller saves,
/// so a review is one database transaction
/// </summary>
public sealed class LedgerInbox(AppDbContext db)
{
    private const int TransferWindowDays = 5;

    public async Task<IReadOnlyList<InboxPayee>> PayeesAsync(CancellationToken ct)
    {
        var payees = await db.Set<Payee>().Where(p => p.ArchivedAt == null).OrderBy(p => p.Name).ToListAsync(ct);
        var ids = payees.Select(p => p.Id).ToList();
        var names = (await db.Set<PayeeBankName>().Where(b => ids.Contains(b.PayeeId)).ToListAsync(ct))
            .ToLookup(b => b.PayeeId, b => b.Name);
        return payees.Select(p => new InboxPayee(p.Id, p.Name, p.DefaultCategoryId, names[p.Id].ToList(), p.TransferAccountId)).ToList();
    }

    /// <summary>The ids of accounts that aren't archived</summary>
    public async Task<IReadOnlySet<Guid>> ActiveAccountIdsAsync(CancellationToken ct) =>
        (await db.Set<Account>().Where(a => a.ArchivedAt == null).Select(a => a.Id).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlyList<InboxCategory>> CategoriesAsync(CancellationToken ct) =>
        (await db.Set<Category>().Where(c => c.ArchivedAt == null && c.Role == null).OrderBy(c => c.Name).ToListAsync(ct))
        .Select(c => new InboxCategory(c.Id, c.Name, c.Kind == CategoryKind.Income))
        .ToList();

    public async Task<IReadOnlyList<WaitingTransaction>> WaitingAsync(CancellationToken ct)
    {
        var waiting = await db.Set<Transaction>().Where(t => t.IsWaiting)
            .OrderByDescending(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, a => a.Name, ct);
        return waiting.Select(t => new WaitingTransaction(t.Id, t.AccountId, accounts.GetValueOrDefault(t.AccountId, ""), t.Date, t.Amount, t.DayOrder)).ToList();
    }

    public Task<int> WaitingCountAsync(CancellationToken ct) => db.Set<Transaction>().CountAsync(t => t.IsWaiting, ct);

    public async Task<IReadOnlyList<TransactionSummary>> DescribeAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, a => a.Name, ct);
        var payees = await db.Set<Payee>().ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var categories = await db.Set<Category>().ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        return transactions.Select(t => new TransactionSummary(
            t.Id, t.Date, accounts.GetValueOrDefault(t.AccountId, ""),
            t.PayeeId is { } payee ? payees.GetValueOrDefault(payee) : null,
            t.Lines.FirstOrDefault()?.CategoryId is { } category ? categories.GetValueOrDefault(category) : null,
            t.IsWaiting)).ToList();
    }

    /// <summary>
    /// Gives each waiting import its payee and category, or makes it a transfer to or from another account, and teaches the app
    /// the payee's bank name and usual category or transfer account
    /// </summary>
    public async Task<ConfirmReceipt> ConfirmAsync(IReadOnlyList<ConfirmLine> lines, DateTimeOffset now, CancellationToken ct)
    {
        var ids = lines.Select(l => l.TransactionId).Distinct().ToList();
        if (ids.Count != lines.Count)
            throw new LedgerRuleException("items", "Each transaction can be reviewed once");

        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        var categories = await LedgerQueries.CategoriesAsync(db);
        var transferCategory = categories.Values.Single(c => c.Role == CategoryRole.Transfer);
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, ct);
        // Names are unique ignoring case, archived payees included, so an archived name is refused rather than reused
        var payees = (await db.Set<Payee>().ToListAsync(ct)).ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var bankNames = lines.Select(l => CleanBankName(l.BankName)).Where(n => n.Length > 0).Distinct().ToList();
        var saved = (await db.Set<PayeeBankName>().Where(b => bankNames.Contains(b.Name)).ToListAsync(ct)).ToDictionary(b => b.Name);

        var created = new List<Guid>();
        var usual = new List<UsualChange>();
        var learned = new List<BankNameChange>();
        var transfers = new List<ConfirmedTransfer>();
        // An import a transfer line took as its other side, with the account of that line
        var pairedWith = new Dictionary<Guid, Guid>();
        foreach (var line in lines)
        {
            if ((line.CategoryId is null) == (line.TransferAccountId is null))
                throw new LedgerRuleException("categoryId", "Pick a category or an account");
            var transaction = transactions.GetValueOrDefault(line.TransactionId);
            Account? other = null;
            if (line.TransferAccountId is { } otherId && !accounts.TryGetValue(otherId, out other))
                throw new LedgerRuleException("transferAccountId", "Pick an account");
            // A transfer's other side may be reviewed in the same call; that line then only teaches
            var isPaired = transaction is { IsWaiting: false } && other is not null
                && pairedWith.TryGetValue(transaction.Id, out var pairedAccount) && pairedAccount == other.Id;
            if (transaction is null || (!transaction.IsWaiting && !isPaired))
                throw new LedgerRuleException("transactionId", "That transaction isn't waiting for review");
            Category? category = null;
            if (line.CategoryId is { } categoryId && !categories.TryGetValue(categoryId, out category))
                throw new LedgerRuleException("categoryId", "Pick a category");

            var name = Names.Clean(line.PayeeName, "payeeName");
            var isNew = !payees.TryGetValue(name, out var payee);
            if (isNew)
            {
                payee = Payee.Create(Guid.CreateVersion7(), name, null);
                db.Add(payee);
                payees[payee.Name] = payee;
                created.Add(payee.Id);
            }
            if (payee!.IsArchived)
                throw new LedgerRuleException("payeeName", "Pick an active payee");
            if (other is null)
                transaction.Confirm(payee, category!);
            else if (!isPaired)
                transfers.Add(await ConfirmTransferAsync(transaction, other, accounts, transferCategory, lines, pairedWith, ct));

            var changesUsual = other is null ? payee.DefaultCategoryId != category!.Id : payee.TransferAccountId != other.Id;
            if (changesUsual)
            {
                if (!created.Contains(payee.Id))
                    usual.Add(new UsualChange(payee.Id, payee.DefaultCategoryId, payee.TransferAccountId));
                if (other is null)
                    payee.SetDefaultCategory(category);
                else
                    payee.SetTransferAccount(other);
            }

            var bankName = CleanBankName(line.BankName);
            if (bankName.Length == 0)
                continue;
            if (!saved.TryGetValue(bankName, out var row))
            {
                row = new PayeeBankName { Id = Guid.CreateVersion7(), PayeeId = payee.Id, Name = bankName };
                db.Add(row);
                saved[bankName] = row;
                learned.Add(new BankNameChange(bankName, payee.Id, null));
            }
            else if (row.PayeeId != payee.Id)
            {
                learned.Add(new BankNameChange(bankName, payee.Id, row.PayeeId));
                row.PayeeId = payee.Id;
            }
        }
        return new ConfirmReceipt(lines.Select(l => l.TransactionId).ToList(), created, usual, learned, transfers);
    }

    /// <summary>
    /// Makes the import one side of a transfer. When the other account is tracked by transactions, its side is a waiting import
    /// with the opposite amount within five days if there is one, else a new entry waiting for its bank
    /// </summary>
    private async Task<ConfirmedTransfer> ConfirmTransferAsync(
        Transaction transaction, Account other, IReadOnlyDictionary<Guid, Account> accounts, Category transferCategory,
        IReadOnlyList<ConfirmLine> lines, Dictionary<Guid, Guid> pairedWith, CancellationToken ct)
    {
        var own = accounts[transaction.AccountId];
        var groupId = Guid.CreateVersion7();
        transaction.ConfirmAsTransfer(own, other, groupId, transferCategory);
        if (other.TrackedBy != TrackedBy.Transactions)
            return new ConfirmedTransfer(transaction.Id, null, false);

        var paired = await FindWaitingMatchAsync(transaction, other, lines, ct);
        if (paired is not null)
        {
            paired.ConfirmAsTransfer(other, own, groupId, transferCategory);
            pairedWith[paired.Id] = own.Id;
            return new ConfirmedTransfer(transaction.Id, paired.Id, false);
        }

        var leg = Transaction.NewTransferLeg(groupId);
        leg.SetTransferLeg(other, own, transaction.Date, -transaction.Amount, null, transferCategory,
            await LedgerQueries.NextDayOrderWithPendingAsync(db, transaction.Date));
        db.Add(leg);
        return new ConfirmedTransfer(transaction.Id, leg.Id, true);
    }

    /// <summary>The closest waiting import in the account with the opposite amount, earliest first; one another line of the review uses differently is left alone</summary>
    private async Task<Transaction?> FindWaitingMatchAsync(Transaction transaction, Account other, IReadOnlyList<ConfirmLine> lines, CancellationToken ct)
    {
        var (from, to) = (transaction.Date.AddDays(-TransferWindowDays), transaction.Date.AddDays(TransferWindowDays));
        var amount = -transaction.Amount;
        var found = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => t.IsWaiting && t.AccountId == other.Id && t.Amount == amount && t.Date >= from && t.Date <= to)
            .ToListAsync(ct);
        // Waiting ones changed earlier in this review are still waiting in the database
        return found
            .Where(t => t.IsWaiting)
            .Where(t => !lines.Any(l => l.TransactionId == t.Id && l.TransferAccountId != transaction.AccountId))
            .OrderBy(t => Math.Abs(t.Date.DayNumber - transaction.Date.DayNumber)).ThenBy(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .FirstOrDefault();
    }

    /// <summary>
    /// Puts a review back as it was; does nothing if none of its transactions is still reviewed. Returns the ids of entries made
    /// for a transfer that took a bank record since and so wait in the Inbox again, for the caller to put that record back
    /// </summary>
    public async Task<IReadOnlyList<Guid>> UndoConfirmAsync(ConfirmReceipt receipt, DateTimeOffset now, CancellationToken ct)
    {
        var wanted = receipt.TransactionIds.Concat(receipt.Transfers.Where(t => t.OtherTransactionId != null).Select(t => t.OtherTransactionId!.Value)).ToList();
        var transactions = (await db.Set<Transaction>().Include(t => t.AllLines).Where(t => wanted.Contains(t.Id)).ToListAsync(ct))
            .ToDictionary(t => t.Id);
        var reviewed = receipt.TransactionIds.Select(transactions.GetValueOrDefault).OfType<Transaction>().Where(t => !t.IsWaiting).ToList();
        if (reviewed.Count == 0)
            return [];

        var takenBack = new List<Guid>();
        foreach (var transfer in receipt.Transfers)
        {
            if (!transactions.TryGetValue(transfer.TransactionId, out var own) || own.IsWaiting || !own.IsTransfer)
                continue;
            var group = own.TransferGroupId;
            own.UnconfirmTransfer();
            if (transfer.OtherTransactionId is not { } otherId || !transactions.TryGetValue(otherId, out var other)
                || other.IsWaiting || other.TransferGroupId != group)
                continue;

            // A side made for the transfer goes unless a bank record has merged into it; one that was an import goes back to waiting
            if (transfer.Created && !other.FromBank)
                other.Remove(now);
            else
            {
                other.UnconfirmTransfer();
                if (transfer.Created)
                    takenBack.Add(other.Id);
            }
        }
        foreach (var transaction in reviewed.Where(t => !t.IsWaiting))
            transaction.Unconfirm();

        var payeeIds = receipt.UsualChanges.Select(c => c.PayeeId).Concat(receipt.CreatedPayeeIds).ToList();
        var payees = await db.Set<Payee>().Where(p => payeeIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var change in receipt.UsualChanges.AsEnumerable().Reverse())
            if (payees.TryGetValue(change.PayeeId, out var payee))
                payee.RestoreUsual(change.PreviousCategoryId, change.PreviousTransferAccountId);

        var names = receipt.BankNameChanges.Select(c => c.Name).Distinct().ToList();
        var saved = await db.Set<PayeeBankName>().Where(b => names.Contains(b.Name)).ToDictionaryAsync(b => b.Name, ct);
        foreach (var change in receipt.BankNameChanges.AsEnumerable().Reverse())
        {
            if (!saved.TryGetValue(change.Name, out var row) || row.PayeeId != change.PayeeId)
                continue;
            if (change.PreviousPayeeId is { } previous)
                row.PayeeId = previous;
            else
                row.DeletedAt ??= now;
        }

        // A payee someone has used since stays
        var used = await db.Set<Transaction>().Where(t => t.PayeeId != null && receipt.CreatedPayeeIds.Contains(t.PayeeId.Value))
            .Where(t => !receipt.TransactionIds.Contains(t.Id)).Select(t => t.PayeeId!.Value).Distinct().ToListAsync(ct);
        foreach (var id in receipt.CreatedPayeeIds.Except(used))
            if (payees.TryGetValue(id, out var payee))
                payee.DeletedAt ??= now;
        return takenBack;
    }

    /// <summary>
    /// Takes the imports that were confirmed as transfers out of their transfers before they are removed: each goes back to waiting
    /// and its other side is removed, or goes back to waiting if a bank record is part of it. Returns the ids put back to waiting
    /// </summary>
    public async Task<IReadOnlyList<Guid>> ReleaseTransfersAsync(IReadOnlyCollection<Guid> transactionIds, DateTimeOffset now, CancellationToken ct)
    {
        var own = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => transactionIds.Contains(t.Id) && t.TransferGroupId != null && !t.IsWaiting).ToListAsync(ct);
        if (own.Count == 0)
            return [];

        var groups = own.Select(t => t.TransferGroupId!.Value).Distinct().ToList();
        var legs = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => t.TransferGroupId != null && groups.Contains(t.TransferGroupId.Value)).ToListAsync(ct);
        var waiting = new List<Guid>();
        foreach (var transaction in own.Where(t => t.IsTransfer))
        {
            foreach (var other in legs.Where(l => l.Id != transaction.Id && l.TransferGroupId == transaction.TransferGroupId).ToList())
            {
                if (!other.FromBank)
                {
                    other.Remove(now);
                    continue;
                }
                other.UnconfirmTransfer();
                waiting.Add(other.Id);
            }
            transaction.UnconfirmTransfer();
        }
        return waiting;
    }

    /// <summary>Gives waiting imports the date their bank record had, going to the end of that day; one with that date already is left alone</summary>
    public async Task RedateWaitingAsync(IReadOnlyDictionary<Guid, DateOnly> dates, CancellationToken ct)
    {
        var ids = dates.Keys.ToList();
        // Ones put back to waiting in this change are not waiting in the database yet
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, ct);
        foreach (var transaction in transactions.Where(t => t.IsWaiting && t.Date != dates[t.Id]))
            transaction.RedateWaiting(accounts[transaction.AccountId], dates[transaction.Id], await LedgerQueries.NextDayOrderWithPendingAsync(db, dates[transaction.Id]));
    }

    internal static string CleanBankName(string? name)
    {
        var cleaned = (name ?? "").Trim().ToUpperInvariant();
        return cleaned.Length <= PayeeBankName.MaxLength ? cleaned : cleaned[..PayeeBankName.MaxLength];
    }
}
