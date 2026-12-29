using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

public sealed partial class LedgerInbox
{
    /// <summary>
    /// Gives each waiting import its payee and category, or makes it a transfer to or from another account, and teaches the app
    /// the payee's bank name and usual category or transfer account. When automatic, a line may have neither a category nor an
    /// account, and nothing is learned about what is usual, since you didn't choose it
    /// </summary>
    public async Task<ConfirmReceipt> ConfirmAsync(IReadOnlyList<ConfirmLine> lines, DateTimeOffset now, CancellationToken ct, bool automatic = false)
    {
        var ids = lines.Select(l => l.TransactionId).Distinct().ToList();
        if (ids.Count != lines.Count)
            throw new LedgerRuleException("items", "Each transaction can be reviewed once");

        var transactions = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        var categories = await LedgerQueries.CategoriesAsync(db);
        var transferCategory = categories.Values.Single(c => c.Role == CategoryRole.Transfer);
        var accounts = await db.Set<Account>().ToDictionaryAsync(a => a.Id, ct);
        // Names are unique ignoring case, archived payees included, so using an archived name brings that payee back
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
            if ((line.CategoryId is null) == (line.TransferAccountId is null) && !(automatic && line.CategoryId is null))
                throw new LedgerRuleException("categoryId", "Pick a category or an account");
            var transaction = transactions.GetValueOrDefault(line.TransactionId);
            Account? other = null;
            if (line.TransferAccountId is { } otherId && !accounts.TryGetValue(otherId, out other))
                throw new LedgerRuleException("transferAccountId", "Pick an account");
            // A transfer's other side may be reviewed in the same call; that line then only teaches
            var isPaired = transaction is { NeedsReview: false } && other is not null
                && pairedWith.TryGetValue(transaction.Id, out var pairedAccount) && pairedAccount == other.Id;
            if (transaction is null || (!transaction.NeedsReview && !isPaired))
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
            while (automatic && payee!.MergedIntoId is { } into)
                payee = payees.Values.First(p => p.Id == into);
            if (payee!.MergedIntoId is null)
                payee.Restore();
            if (payee.IsArchived)
                throw new LedgerRuleException("payeeName", "Pick an active payee");
            if (!automatic)
                transaction.Mark(ReviewStatus.Reviewed);
            // A rule ignores a charge only as it arrives, so what you chose on one already counting stays
            var arriving = transaction.IsWaiting;
            if (other is null)
            {
                transaction.CheckCurrentAccount(accounts[transaction.AccountId]);
                if (category is null)
                    transaction.CountUncategorized(payee);
                else
                    transaction.Confirm(payee, category);
                transaction.SetReviewNotes(line.Notes);
                if (arriving && line.Ignore != IgnoredFrom.None)
                    transaction.Ignore(line.Ignore);
            }
            else if (isPaired)
                AddPairedNotes(transaction, line.Notes, transactions.Values);
            else
                transfers.Add(await ConfirmTransferAsync(transaction, other, accounts, transferCategory, lines, pairedWith, ct));

            if (!line.Teaches)
                continue;

            var changesUsual = !automatic && (other is null ? payee.DefaultCategoryId != category!.Id : payee.TransferAccountId != other.Id);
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
    /// Makes the import one side of a transfer. When the other account is tracked by transactions, its side is an import that is waiting
    /// or filed as a one-sided transfer, with the opposite amount within five days if there is one, else a new entry waiting for its bank
    /// </summary>
    private async Task<ConfirmedTransfer> ConfirmTransferAsync(
        Transaction transaction, Account other, IReadOnlyDictionary<Guid, Account> accounts, Category transferCategory,
        IReadOnlyList<ConfirmLine> lines, Dictionary<Guid, Guid> pairedWith, CancellationToken ct)
    {
        var own = accounts[transaction.AccountId];
        var groupId = Guid.CreateVersion7();
        transaction.ConfirmAsTransfer(own, other, groupId, transferCategory);
        transaction.SetReviewNotes(lines.Single(l => l.TransactionId == transaction.Id).Notes);
        if (other.TrackedBy != TrackedBy.Transactions)
            return new ConfirmedTransfer(transaction.Id, null, false);

        var paired = await FindWaitingMatchAsync(transaction, other, lines, ct);
        if (paired is not null)
        {
            paired.JoinTransfer(other, own, groupId, transferCategory);
            // Both sides are one row in the list, so a side you already looked at settles the other
            if (transaction.Review == ReviewStatus.Unreviewed)
                transaction.Mark(paired.Review);
            else
                paired.Mark(transaction.Review);
            if (paired.Notes is null)
                paired.SetReviewNotes(transaction.Notes);
            pairedWith[paired.Id] = own.Id;
            return new ConfirmedTransfer(transaction.Id, paired.Id, false);
        }

        var leg = Transaction.NewTransferLeg(groupId);
        leg.SetTransferLeg(other, own, transaction.Date, -transaction.Amount, transaction.Notes, transferCategory,
            await LedgerQueries.NextDayOrderWithPendingAsync(db, transaction.Date));
        leg.Mark(transaction.Review);
        db.Add(leg);
        return new ConfirmedTransfer(transaction.Id, leg.Id, true);
    }

    // Each side keeps the note typed on it, and a side with none takes the other's
    private static void AddPairedNotes(Transaction paired, string? notes, IEnumerable<Transaction> reviewed)
    {
        if (string.IsNullOrWhiteSpace(notes))
            return;
        paired.SetReviewNotes(notes);
        var other = reviewed.FirstOrDefault(t => t.Id != paired.Id && t.TransferGroupId == paired.TransferGroupId);
        if (other is { Notes: null })
            other.SetReviewNotes(notes);
    }

    /// <summary>The closest waiting import or one-sided transfer in the account with the opposite amount, earliest first; one another line of the review uses differently is left alone</summary>
    private async Task<Transaction?> FindWaitingMatchAsync(Transaction transaction, Account other, IReadOnlyList<ConfirmLine> lines, CancellationToken ct)
    {
        var (from, to) = (transaction.Date.AddDays(-TransferWindowDays), transaction.Date.AddDays(TransferWindowDays));
        var amount = -transaction.Amount;
        var found = await LedgerQueries.NeedingReview(db).Include(t => t.AllLines)
            .Where(t => t.AccountId == other.Id && t.Amount == amount && t.Date >= from && t.Date <= to)
            .ToListAsync(ct);
        var oneSided = await LedgerQueries.OneSidedTransfers(db).Include(t => t.AllLines)
            .Where(t => t.AccountId == other.Id && t.Amount == amount && t.Date >= from && t.Date <= to)
            .ToListAsync(ct);
        // Ones changed earlier in this review are still unchanged in the database
        return found.Where(t => t.NeedsReview).Concat(oneSided.Where(t => !t.IsTransfer))
            .Where(t => !lines.Any(l => l.TransactionId == t.Id && l.TransferAccountId != transaction.AccountId))
            .OrderBy(t => Math.Abs(t.Date.DayNumber - transaction.Date.DayNumber)).ThenBy(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .FirstOrDefault();
    }
}
