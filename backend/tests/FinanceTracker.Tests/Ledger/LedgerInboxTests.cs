using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Ledger;

public class LedgerInboxTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static string BankName() => LedgerApi.Unique("CHIPOTLE").ToUpperInvariant();

    private async Task<Guid> WaitingAsync(Guid accountId, DateOnly date, decimal amount)
    {
        var line = new ImportedLine(Guid.NewGuid(), date, amount);
        await using var db = fixture.CreateDb();
        await new LedgerImports(db).AddWaitingAsync(accountId, [line], default);
        await db.SaveChangesAsync();
        return line.TransactionId;
    }

    private async Task<ConfirmReceipt> ConfirmAsync(params ConfirmLine[] lines)
    {
        await using var db = fixture.CreateDb();
        var receipt = await new LedgerInbox(db).ConfirmAsync(lines, DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();
        return receipt;
    }

    private async Task UndoAsync(ConfirmReceipt receipt)
    {
        await using var db = fixture.CreateDb();
        await new LedgerInbox(db).UndoConfirmAsync(receipt, DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();
    }

    private async Task<Transaction> TransactionAsync(Guid id)
    {
        await using var db = fixture.CreateDb();
        return await db.Set<Transaction>().IgnoreQueryFilters().Include(t => t.AllLines).SingleAsync(t => t.Id == id);
    }

    private async Task<List<PayeeBankName>> BankNamesAsync(string name)
    {
        await using var db = fixture.CreateDb();
        return await db.Set<PayeeBankName>().Where(b => b.Name == name).ToListAsync();
    }

    private async Task<Payee?> PayeeAsync(Guid id, bool deleted = false)
    {
        await using var db = fixture.CreateDb();
        return await db.Set<Payee>().IgnoreQueryFilters().SingleOrDefaultAsync(p => p.Id == id && (deleted || p.DeletedAt == null));
    }

    [Fact]
    public async Task R33_Confirming_with_an_existing_payees_name_in_any_case_uses_that_payee_and_teaches_it()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (food, other) = (await api.CreateCategoryAsync(), await api.CreateCategoryAsync());
        var payee = await api.CreatePayeeAsync(other.Id);
        var id = await WaitingAsync(account.Id, new DateOnly(2051, 3, 1), -12.50m);
        var bank = BankName();

        var receipt = await ConfirmAsync(new ConfirmLine(id, payee.Name.ToUpperInvariant(), food.Id, bank));

        var confirmed = await TransactionAsync(id);
        Assert.False(confirmed.IsWaiting);
        Assert.Equal(payee.Id, confirmed.PayeeId);
        Assert.Equal((food.Id, -12.50m), (confirmed.Lines.Single().CategoryId, confirmed.Lines.Single().Amount));
        Assert.Equal(new DateOnly(2051, 3, 1), confirmed.Date);
        Assert.Empty(receipt.CreatedPayeeIds);
        Assert.Equal([new UsualChange(payee.Id, other.Id)], receipt.UsualChanges);
        Assert.Equal([new BankNameChange(bank, payee.Id, null)], receipt.BankNameChanges);
        Assert.Equal(food.Id, (await PayeeAsync(payee.Id))!.DefaultCategoryId);
        Assert.Equal(payee.Id, Assert.Single(await BankNamesAsync(bank)).PayeeId);
    }

    [Fact]
    public async Task R33_Confirming_with_a_new_name_creates_one_payee_shared_by_lines_with_the_same_name()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var day = new DateOnly(2051, 3, 2);
        var (a, b) = (await WaitingAsync(account.Id, day, -5.00m), await WaitingAsync(account.Id, day, -6.00m));
        var name = LedgerApi.Unique("Corner Deli");

        var receipt = await ConfirmAsync(new ConfirmLine(a, name, food.Id, BankName()), new ConfirmLine(b, name.ToUpperInvariant(), food.Id, BankName()));

        var created = Assert.Single(receipt.CreatedPayeeIds);
        Assert.Equal([created, created], [(await TransactionAsync(a)).PayeeId!.Value, (await TransactionAsync(b)).PayeeId!.Value]);
        var payee = (await PayeeAsync(created))!;
        Assert.Equal((name, food.Id), (payee.Name, payee.DefaultCategoryId));
        Assert.Single(await api.PayeesAsync(), p => p.Name == name);
        Assert.Empty(receipt.UsualChanges);
    }

    [Fact]
    public async Task R17_Confirming_with_an_archived_payees_name_brings_that_payee_back()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var archived = await api.CreatePayeeAsync();
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{archived.Id}/archive");
        var id = await WaitingAsync(account.Id, new DateOnly(2051, 4, 3), -5.00m);

        await ConfirmAsync(new ConfirmLine(id, archived.Name.ToUpperInvariant(), food.Id, BankName()));

        Assert.Equal(archived.Id, (await TransactionAsync(id)).PayeeId);
        Assert.Equal(food.Id, (await api.PayeesAsync()).Single(p => p.Id == archived.Id).DefaultCategoryId);
    }

    [Fact]
    public async Task R33_Confirming_with_a_merged_payees_name_is_refused_and_changes_nothing()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var (merged, survivor) = (await api.CreatePayeeAsync(), await api.CreatePayeeAsync());
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{merged.Id}/merge", new MergePayeeRequest(survivor.Id));
        var id = await WaitingAsync(account.Id, new DateOnly(2051, 4, 2), -5.00m);

        var error = await Assert.ThrowsAsync<LedgerRuleException>(() => ConfirmAsync(new ConfirmLine(id, merged.Name.ToUpperInvariant(), food.Id, BankName())));

        Assert.Equal("payeeName", error.Field);
        Assert.True((await TransactionAsync(id)).IsWaiting);
    }

    [Fact]
    public async Task R33_Learning_moves_a_bank_name_from_another_payee_and_changes_nothing_when_it_is_already_there()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var (first, second) = (await api.CreatePayeeAsync(food.Id), await api.CreatePayeeAsync(food.Id));
        var bank = BankName();
        var day = new DateOnly(2051, 3, 3);
        var (a, b, c) = (await WaitingAsync(account.Id, day, -1.00m), await WaitingAsync(account.Id, day, -2.00m), await WaitingAsync(account.Id, day, -3.00m));

        await ConfirmAsync(new ConfirmLine(a, first.Name, food.Id, bank));
        var again = await ConfirmAsync(new ConfirmLine(b, first.Name, food.Id, bank));
        var moved = await ConfirmAsync(new ConfirmLine(c, second.Name, food.Id, bank));

        Assert.Empty(again.BankNameChanges);
        Assert.Empty(again.UsualChanges);
        Assert.Equal([new BankNameChange(bank, second.Id, first.Id)], moved.BankNameChanges);
        Assert.Equal(second.Id, Assert.Single(await BankNamesAsync(bank)).PayeeId);
    }

    [Fact]
    public async Task R33_A_confirmed_transaction_counts_in_reports_and_appears_in_the_transaction_list()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var day = new DateOnly(2052, 6, 1);
        var id = await WaitingAsync(account.Id, day, -12.00m);
        Assert.Equal(0m, (await api.SummaryAsync(day, day)).Spending);
        Assert.DoesNotContain(await api.TransactionsAsync(account.Id), t => t.Id == id);

        await ConfirmAsync(new ConfirmLine(id, LedgerApi.Unique("Deli"), food.Id, BankName()));

        var summary = await api.SummaryAsync(day, day);
        Assert.Equal(12.00m, summary.Spending);
        Assert.Contains(summary.SpendingByCategory, c => c.CategoryId == food.Id);
        Assert.Contains(await api.TransactionsAsync(account.Id), t => t.Id == id);
    }

    [Fact]
    public async Task R33_Undoing_a_review_puts_back_the_waiting_import_usual_categories_bank_names_and_created_payees()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (food, other) = (await api.CreateCategoryAsync(), await api.CreateCategoryAsync());
        var existing = await api.CreatePayeeAsync(other.Id);
        var other2 = await api.CreatePayeeAsync(other.Id);
        var bankA = BankName();
        var bankB = BankName();
        var day = new DateOnly(2052, 6, 2);
        var (a, b, c) = (await WaitingAsync(account.Id, day, -1.00m), await WaitingAsync(account.Id, day, -2.00m), await WaitingAsync(account.Id, day, -3.00m));
        await ConfirmAsync(new ConfirmLine(c, other2.Name, other.Id, bankB));
        var before = await TransactionAsync(a);
        var newName = LedgerApi.Unique("Brand New");

        var receipt = await ConfirmAsync(new ConfirmLine(a, existing.Name, food.Id, bankA), new ConfirmLine(b, newName, food.Id, bankB));
        Assert.Equal(2, receipt.BankNameChanges.Count);
        await UndoAsync(receipt);
        await UndoAsync(receipt);

        foreach (var id in new[] { a, b })
        {
            var t = await TransactionAsync(id);
            Assert.True(t.IsWaiting);
            Assert.Null(t.PayeeId);
            Assert.Null(t.Lines.Single().CategoryId);
        }
        Assert.Equal((before.Date, before.DayOrder, before.Amount), ((await TransactionAsync(a)).Date, (await TransactionAsync(a)).DayOrder, (await TransactionAsync(a)).Amount));
        Assert.Equal(other.Id, (await PayeeAsync(existing.Id))!.DefaultCategoryId);
        Assert.Empty(await BankNamesAsync(bankA));
        Assert.Equal(other2.Id, Assert.Single(await BankNamesAsync(bankB)).PayeeId);
        Assert.Null(await PayeeAsync(receipt.CreatedPayeeIds.Single()));
        Assert.DoesNotContain(await api.PayeesAsync(includeArchived: true), p => p.Name == newName);
        Assert.Equal(3.00m, (await api.SummaryAsync(day, day)).Spending);
    }

    [Fact]
    public async Task R33_Undoing_is_refused_for_a_transaction_split_since()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (food, other) = (await api.CreateCategoryAsync(), await api.CreateCategoryAsync());
        var id = await WaitingAsync(account.Id, new DateOnly(2052, 6, 3), -10.00m);
        var receipt = await ConfirmAsync(new ConfirmLine(id, LedgerApi.Unique("Deli"), food.Id, BankName()));
        var saved = (await api.TransactionsAsync(account.Id)).Single(t => t.Id == id);
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{id}",
            saved.ToUpdate() with { Lines = [new LineInput(food.Id, -4.00m), new LineInput(other.Id, -6.00m)] });

        await Assert.ThrowsAsync<LedgerRuleException>(() => UndoAsync(receipt));
        Assert.False((await TransactionAsync(id)).IsWaiting);
    }

    [Fact]
    public async Task R33_Only_waiting_transactions_can_be_confirmed_and_only_with_an_active_income_or_spending_category()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var old = await api.CreateCategoryAsync();
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{old.Id}/archive");
        var transfer = (await api.CategoriesAsync()).Single(c => c.Role == CategoryRole.Transfer);
        var id = await WaitingAsync(account.Id, new DateOnly(2052, 6, 4), -8.00m);
        var name = LedgerApi.Unique("Deli");

        Assert.Equal("categoryId", (await Assert.ThrowsAsync<LedgerRuleException>(() => ConfirmAsync(new ConfirmLine(id, name, old.Id, BankName())))).Field);
        Assert.Equal("categoryId", (await Assert.ThrowsAsync<LedgerRuleException>(() => ConfirmAsync(new ConfirmLine(id, name, transfer.Id, BankName())))).Field);
        Assert.Equal("categoryId", (await Assert.ThrowsAsync<LedgerRuleException>(() => ConfirmAsync(new ConfirmLine(id, name, Guid.NewGuid(), BankName())))).Field);
        Assert.True((await TransactionAsync(id)).IsWaiting);
        Assert.DoesNotContain(await api.PayeesAsync(), p => p.Name == name);

        await ConfirmAsync(new ConfirmLine(id, name, food.Id, BankName()));
        await Assert.ThrowsAsync<LedgerRuleException>(() => ConfirmAsync(new ConfirmLine(id, name, food.Id, BankName())));
        var manual = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m));
        await Assert.ThrowsAsync<LedgerRuleException>(() => ConfirmAsync(new ConfirmLine(manual.Id, name, food.Id, BankName())));
    }

    [Fact]
    public async Task R33_The_inbox_lists_active_payees_with_bank_names_active_categories_and_waiting_imports_newest_first()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var income = await api.CreateCategoryAsync(LedgerApi.NewCategory(kind: CategoryKind.Income));
        var gone = await api.CreateCategoryAsync();
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{gone.Id}/archive");
        var payee = await api.CreatePayeeAsync(income.Id);
        var old = await api.CreatePayeeAsync();
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{old.Id}/archive");
        var bank = BankName();
        var (early, late) = (await WaitingAsync(account.Id, new DateOnly(2053, 1, 1), -1.00m), await WaitingAsync(account.Id, new DateOnly(2053, 1, 2), -2.00m));
        var learned = await WaitingAsync(account.Id, new DateOnly(2053, 1, 3), -3.00m);
        await ConfirmAsync(new ConfirmLine(learned, payee.Name, income.Id, bank));

        await using var db = fixture.CreateDb();
        var inbox = new LedgerInbox(db);
        var payees = await inbox.PayeesAsync(default);
        var categories = await inbox.CategoriesAsync(default);
        var waiting = (await inbox.WaitingAsync(default)).Where(w => w.AccountId == account.Id).ToList();

        var mine = payees.Single(p => p.Id == payee.Id);
        Assert.Equal((payee.Name, income.Id, bank), (mine.Name, mine.UsualCategoryId, mine.BankNames.Single()));
        Assert.DoesNotContain(payees, p => p.Id == old.Id);
        Assert.True(categories.Single(c => c.Id == income.Id).IsIncome);
        Assert.DoesNotContain(categories, c => c.Id == gone.Id);
        Assert.Equal([late, early], waiting.Select(w => w.Id));
        Assert.Equal((account.Name, -2.00m), (waiting[0].AccountName, waiting[0].Amount));
        Assert.True(await inbox.WaitingCountAsync(null, null, default) >= 2);
        var described = await inbox.DescribeAsync([early, learned, Guid.NewGuid()], default);
        Assert.Equal(2, described.Count);
        Assert.Equal((payee.Name, income.Name, false), (described.Single(d => d.Id == learned).PayeeName, described.Single(d => d.Id == learned).CategoryName, described.Single(d => d.Id == learned).IsWaiting));
        Assert.True(described.Single(d => d.Id == early).IsWaiting);
    }

    [Fact]
    public async Task R17_Merging_a_payee_moves_its_bank_names_to_the_survivor()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var (duplicate, survivor) = (await api.CreatePayeeAsync(), await api.CreatePayeeAsync());
        var bank = BankName();
        var id = await WaitingAsync(account.Id, new DateOnly(2053, 2, 1), -4.00m);
        await ConfirmAsync(new ConfirmLine(id, duplicate.Name, food.Id, bank));

        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{duplicate.Id}/merge", new MergePayeeRequest(survivor.Id));

        Assert.Equal(survivor.Id, Assert.Single(await BankNamesAsync(bank)).PayeeId);
    }
}
