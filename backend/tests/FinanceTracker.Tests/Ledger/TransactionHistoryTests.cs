using System.Net;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory;
using FinanceTracker.Tests.Platform;
using K = FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory.HistoryChangeKind;

namespace FinanceTracker.Tests.Ledger;

public class TransactionHistoryTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task History_shows_a_split_being_made_changed_and_removed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, shopping) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"));
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -80.00m, groceries.Id));
        async Task Put(params (Guid Category, decimal Amount)[] lines) =>
            await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}",
                created.ToUpdate() with { Lines = [.. lines.Select(l => new FinanceTracker.Api.Modules.Ledger.Domain.LineInput(l.Category, l.Amount))] });

        await Put((groceries.Id, -50.00m), (shopping.Id, -30.00m));
        await Put((groceries.Id, -55.00m), (shopping.Id, -25.00m));
        await Put((shopping.Id, -80.00m));

        var history = await HistoryAsync(api, created.Id);

        Assert.Equal([[K.Category], [K.Split], [K.Split], [K.Added]], history.Select(e => e.Changes.Select(c => c.Kind).ToArray()));
        Assert.Equal(("Split", "Shopping"), (history[0].Changes[0].From, history[0].Changes[0].To));
        Assert.Equal([new HistoryLine("Groceries", -55.00m), new HistoryLine("Shopping", -25.00m)], history[1].Changes[0].Lines!);
        Assert.Equal([new HistoryLine("Groceries", -50.00m), new HistoryLine("Shopping", -30.00m)], history[2].Changes[0].Lines!);
    }

    [Fact]
    public async Task History_lists_each_save_newest_first_with_names_and_amounts()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (misc, groceries) = (await api.CategoryAsync("Misc"), await api.CategoryAsync("Groceries"));
        var payee = await api.CreatePayeeAsync();
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -41.10m, misc.Id));

        var edited = await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}",
            created.ToUpdate() with { Amount = -42.10m, PayeeId = payee.Id, Lines = [new(groceries.Id, -42.10m)] });
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}",
            edited.ToUpdate() with { Notes = "Dinner", Date = new DateOnly(2027, 1, 12) });
        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{created.Id}");
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, $"/api/transactions/{created.Id}/restore");

        var history = await HistoryAsync(api, created.Id);

        Assert.Equal([[K.Restored], [K.Deleted], [K.Date, K.Notes], [K.Amount, K.Payee, K.Category], [K.Added]],
            history.Select(e => e.Changes.Select(c => c.Kind).ToArray()));
        var save = history[3].Changes;
        Assert.Equal((-41.10m, -42.10m), (save[0].FromAmount, save[0].ToAmount));
        Assert.Equal((null, payee.Name), (save[1].From, save[1].To));
        Assert.Equal(("Misc", "Groceries"), (save[2].From, save[2].To));
        Assert.Equal(("2027-01-10", "2027-01-12"), (history[2].Changes[0].From, history[2].Changes[0].To));
        Assert.Equal((null, "Dinner"), (history[2].Changes[1].From, history[2].Changes[1].To));
        Assert.All(history, e => Assert.Equal("Manual", e.Source));
    }

    [Fact]
    public async Task History_leaves_out_changes_to_the_order_within_a_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m));
        var second = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m));

        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{second.Id}/move", new MoveTransactionRequest(first.Id, null));
        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{second.Id}/move",
            new MoveTransactionRequest(null, null, new DateOnly(2027, 1, 13)));

        Assert.Equal([[K.Date], [K.Added]], (await HistoryAsync(api, second.Id)).Select(e => e.Changes.Select(c => c.Kind).ToArray()));
        Assert.Equal([[K.Added]], (await HistoryAsync(api, first.Id)).Select(e => e.Changes.Select(c => c.Kind).ToArray()));
    }

    [Fact]
    public async Task A_transfers_history_covers_both_sides_as_one()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, savings, card) = (await api.CreateAccountAsync(), await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var transfer = await api.CreateTransferAsync(savings.Id, card.Id, 250.00m);

        await api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, $"/api/transfers/{transfer.Id}",
            new UpdateTransferRequest(checking.Id, card.Id, transfer.Date, 200.00m, null));

        foreach (var leg in transfer.Legs)
        {
            var history = await HistoryAsync(api, leg.Id);
            Assert.Equal([[K.Amount, K.From], [K.Added]], history.Select(e => e.Changes.Select(c => c.Kind).ToArray()));
            var (amount, from) = (history[0].Changes[0], history[0].Changes[1]);
            Assert.Equal((250.00m, 200.00m), (amount.FromAmount, amount.ToAmount));
            Assert.Equal((savings.Name, checking.Name), (from.From, from.To));
        }
    }

    [Fact]
    public async Task History_of_an_unknown_transaction_is_not_found()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Get, $"/api/transactions/{Guid.NewGuid()}/history")).StatusCode);
    }

    private static Task<List<HistoryEntry>> HistoryAsync(HttpClient api, Guid id) =>
        api.SendOkAsync<List<HistoryEntry>>(HttpMethod.Get, $"/api/transactions/{id}/history");
}
