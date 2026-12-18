using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>An active payee with the bank names it has learned</summary>
public sealed record InboxPayee(Guid Id, string Name, Guid? UsualCategoryId, IReadOnlyList<string> BankNames);

/// <summary>An active income or spending category</summary>
public sealed record InboxCategory(Guid Id, string Name, bool IsIncome);

/// <summary>An import waiting for review</summary>
public sealed record WaitingTransaction(Guid Id, Guid AccountId, string AccountName, DateOnly Date, decimal Amount, int DayOrder);

/// <summary>A few words about a transaction, to show next to one waiting</summary>
public sealed record TransactionSummary(Guid Id, DateOnly Date, string AccountName, string? PayeeName, string? CategoryName, bool IsWaiting);

/// <summary>One import being reviewed; the bank name is what the payee learns</summary>
public sealed record ConfirmLine(Guid TransactionId, string PayeeName, Guid CategoryId, string BankName);

public sealed record UsualChange(Guid PayeeId, Guid? PreviousCategoryId);

/// <summary>A bank name now saved on a payee, and the payee that had it before, if any</summary>
public sealed record BankNameChange(string Name, Guid PayeeId, Guid? PreviousPayeeId);

/// <summary>Everything a review changed, so it can be undone</summary>
public sealed record ConfirmReceipt(
    IReadOnlyList<Guid> TransactionIds, IReadOnlyList<Guid> CreatedPayeeIds,
    IReadOnlyList<UsualChange> UsualChanges, IReadOnlyList<BankNameChange> BankNameChanges);

/// <summary>
/// What the Ingestion module may ask of the ledger to review waiting imports. Nothing here saves: the caller saves,
/// so a review is one database transaction
/// </summary>
public sealed class LedgerInbox(AppDbContext db)
{
    public async Task<IReadOnlyList<InboxPayee>> PayeesAsync(CancellationToken ct)
    {
        var payees = await db.Set<Payee>().Where(p => p.ArchivedAt == null).OrderBy(p => p.Name).ToListAsync(ct);
        var ids = payees.Select(p => p.Id).ToList();
        var names = (await db.Set<PayeeBankName>().Where(b => ids.Contains(b.PayeeId)).ToListAsync(ct))
            .ToLookup(b => b.PayeeId, b => b.Name);
        return payees.Select(p => new InboxPayee(p.Id, p.Name, p.DefaultCategoryId, names[p.Id].ToList())).ToList();
    }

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

    /// <summary>Gives each waiting import its payee and category, and teaches the app the payee's bank name and usual category</summary>
    public async Task<ConfirmReceipt> ConfirmAsync(IReadOnlyList<ConfirmLine> lines, DateTimeOffset now, CancellationToken ct)
    {
        var ids = lines.Select(l => l.TransactionId).Distinct().ToList();
        if (ids.Count != lines.Count)
            throw new LedgerRuleException("items", "Each transaction can be reviewed once");

        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        var categories = await LedgerQueries.CategoriesAsync(db);
        // Names are unique ignoring case, archived payees included, so an archived name is refused rather than reused
        var payees = (await db.Set<Payee>().ToListAsync(ct)).ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var bankNames = lines.Select(l => CleanBankName(l.BankName)).Where(n => n.Length > 0).Distinct().ToList();
        var saved = (await db.Set<PayeeBankName>().Where(b => bankNames.Contains(b.Name)).ToListAsync(ct)).ToDictionary(b => b.Name);

        var created = new List<Guid>();
        var usual = new List<UsualChange>();
        var learned = new List<BankNameChange>();
        foreach (var line in lines)
        {
            var transaction = transactions.GetValueOrDefault(line.TransactionId);
            if (transaction is null || !transaction.IsWaiting)
                throw new LedgerRuleException("transactionId", "That transaction isn't waiting for review");
            if (!categories.TryGetValue(line.CategoryId, out var category))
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
            transaction.Confirm(payee!, category);

            if (payee!.DefaultCategoryId != category.Id)
            {
                if (!created.Contains(payee.Id))
                    usual.Add(new UsualChange(payee.Id, payee.DefaultCategoryId));
                payee.SetDefaultCategory(category);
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
        return new ConfirmReceipt(lines.Select(l => l.TransactionId).ToList(), created, usual, learned);
    }

    /// <summary>Puts a review back as it was; does nothing if none of its transactions is still reviewed</summary>
    public async Task UndoConfirmAsync(ConfirmReceipt receipt, DateTimeOffset now, CancellationToken ct)
    {
        var transactions = await db.Set<Transaction>().Include(t => t.AllLines)
            .Where(t => receipt.TransactionIds.Contains(t.Id)).ToListAsync(ct);
        var reviewed = transactions.Where(t => !t.IsWaiting).ToList();
        if (reviewed.Count == 0)
            return;
        foreach (var transaction in reviewed)
            transaction.Unconfirm();

        var payeeIds = receipt.UsualChanges.Select(c => c.PayeeId).Concat(receipt.CreatedPayeeIds).ToList();
        var payees = await db.Set<Payee>().Where(p => payeeIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var change in receipt.UsualChanges.AsEnumerable().Reverse())
            if (payees.TryGetValue(change.PayeeId, out var payee))
                payee.RestoreDefaultCategory(change.PreviousCategoryId);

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
    }

    internal static string CleanBankName(string? name)
    {
        var cleaned = (name ?? "").Trim().ToUpperInvariant();
        return cleaned.Length <= PayeeBankName.MaxLength ? cleaned : cleaned[..PayeeBankName.MaxLength];
    }
}
