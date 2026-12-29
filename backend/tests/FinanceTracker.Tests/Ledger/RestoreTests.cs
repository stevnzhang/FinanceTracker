using System.Net;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

public class RestoreTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R38_Undoing_a_delete_brings_the_same_transaction_back_in_its_old_place()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var groceries = await api.CategoryAsync("Groceries");
        var day = new DateOnly(2027, 1, 10);
        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: day));
        var middle = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -42.10m, groceries.Id, day) with { Notes = "Dinner" });
        var last = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: day));

        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{middle.Id}");
        var restored = await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, $"/api/transactions/{middle.Id}/restore");

        Assert.Equal((middle.Amount, middle.Notes, groceries.Id), (restored.Amount, restored.Notes, Assert.Single(restored.Lines).CategoryId!.Value));
        Assert.Equal([first.Id, middle.Id, last.Id], (await api.TransactionsAsync(account.Id)).Where(t => t.Date == day).Select(t => t.Id));
        Assert.Equal(HttpStatusCode.OK, (await api.SendAsync(HttpMethod.Post, $"/api/transactions/{middle.Id}/restore")).StatusCode);
    }

    [Fact]
    public async Task R38_A_restored_transaction_goes_before_the_one_that_came_after_it_even_after_a_drag()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2027, 1, 11);
        var t1 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: day));
        var t2 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: day));
        var t3 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: day));
        var t4 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -4.00m, date: day));

        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{t2.Id}");
        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{t4.Id}/move", new MoveTransactionRequest(t1.Id, null));
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, $"/api/transactions/{t2.Id}/restore");

        Assert.Equal([t4.Id, t1.Id, t2.Id, t3.Id], (await api.TransactionsAsync(account.Id)).Where(t => t.Date == day).Select(t => t.Id));
    }

    [Fact]
    public async Task R38_Lines_removed_by_an_earlier_edit_stay_removed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, shopping) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"));
        var split = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -50.00m) with
        {
            Lines = [new LineInput(groceries.Id, -30.00m), new LineInput(shopping.Id, -20.00m)],
        });
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{split.Id}",
            split.ToUpdate() with { Lines = [new LineInput(groceries.Id, -50.00m)] });

        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{split.Id}");
        var restored = await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, $"/api/transactions/{split.Id}/restore");

        Assert.Equal((groceries.Id, -50.00m), (Assert.Single(restored.Lines).CategoryId!.Value, restored.Lines[0].Amount));
    }

    [Fact]
    public async Task R38_A_delete_cant_be_undone_once_its_account_is_archived()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var spent = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m));
        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{spent.Id}");
        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{account.Id}/archive");

        await api.SendRefusedAsync(HttpMethod.Post, $"/api/transactions/{spent.Id}/restore", new { }, "id");
        Assert.DoesNotContain(await api.TransactionsAsync(account.Id), t => t.Id == spent.Id);
    }

    [Fact]
    public async Task R38_Undoing_a_transfer_delete_brings_both_sides_back_together_in_place()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, card) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var day = new DateOnly(2027, 1, 16);
        var before = await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -1.00m, date: day));
        var transfer = await api.CreateTransferAsync(checking.Id, card.Id, 200.00m, day);
        var after = await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -3.00m, date: day));

        await api.SendAsync(HttpMethod.Delete, $"/api/transfers/{transfer.Id}");
        var restored = await api.SendOkAsync<TransferResponse>(HttpMethod.Post, $"/api/transfers/{transfer.Id}/restore");

        Assert.Equal((checking.Id, card.Id, 200.00m, 2), (restored.FromAccountId, restored.ToAccountId, restored.Amount, restored.Legs.Count));
        var outgoing = transfer.Legs.Single(l => l.AccountId == checking.Id);
        Assert.Equal([before.Id, outgoing.Id, after.Id], (await api.TransactionsAsync(checking.Id)).Where(t => t.Date == day).Select(t => t.Id));
        Assert.Single(await api.TransactionsAsync(card.Id), t => t.TransferGroupId == transfer.Id);
    }

    [Fact]
    public async Task R38_A_transfer_side_is_restored_as_a_transfer_and_an_opening_balance_never_is()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, card) = (await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100.00m)), await api.CreateAccountAsync());
        var transfer = await api.CreateTransferAsync(checking.Id, card.Id, 50.00m);
        await api.SendAsync(HttpMethod.Delete, $"/api/transfers/{transfer.Id}");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/transactions/{transfer.Legs[0].Id}/restore", new { }, "id");

        var opening = (await api.TransactionsAsync(checking.Id)).Single();
        await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{checking.Id}",
            checking.ToUpdate() with { TrackedBy = TrackedBy.Balance, OpeningBalance = null, OpeningDate = null });
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/transactions/{opening.Id}/restore", new { }, "id");
    }
}
