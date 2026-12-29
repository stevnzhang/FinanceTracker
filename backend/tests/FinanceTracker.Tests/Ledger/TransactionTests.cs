using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

public class TransactionTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R02_A_split_can_be_removed_and_put_back_and_survives_a_delete()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, shopping) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"));
        var split = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -80.00m) with
        {
            Lines = [new LineInput(groceries.Id, -85.00m), new LineInput(shopping.Id, 5.00m)],
        });
        var url = $"/api/transactions/{split.Id}";

        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, url, split.ToUpdate() with { Lines = [new LineInput(groceries.Id, -80.00m)] });
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, url, split.ToUpdate());
        await api.SendAsync(HttpMethod.Delete, url);
        var restored = await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, url + "/restore");

        Assert.Equal([(groceries.Id, -85.00m), (shopping.Id, 5.00m)], restored.Lines.Select(l => (l.CategoryId!.Value, l.Amount)));
    }

    [Fact]
    public async Task R02_A_split_transaction_keeps_its_lines_in_order()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, shopping) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"));

        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -50.00m) with
        {
            Lines = [new LineInput(groceries.Id, -30.00m), new LineInput(shopping.Id, -20.00m)],
        });

        Assert.Equal(-50.00m, created.Amount);
        Assert.Equal([(groceries.Id, -30.00m), (shopping.Id, -20.00m)], created.Lines.Select(l => (l.CategoryId!.Value, l.Amount)));
    }

    [Fact]
    public async Task R02_Lines_must_add_up_to_the_amount()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var groceries = await api.CategoryAsync("Groceries");

        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(account.Id, -50.00m) with
        {
            Lines = [new LineInput(groceries.Id, -30.00m), new LineInput(groceries.Id, -10.00m)],
        }, "lines");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(account.Id, -50.00m) with { Lines = [] }, "lines");
    }

    [Fact]
    public async Task R32_A_transaction_you_enter_needs_a_category_on_every_line()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions",
            LedgerApi.NewTransaction(account.Id, -12.00m) with { Lines = [new LineInput(Guid.Empty, -12.00m)] }, "lines");
        var missing = await api.SendAsync(HttpMethod.Post, "/api/transactions", new
        {
            id = Guid.NewGuid(), accountId = account.Id, date = "2027-01-10", amount = -12.00m, lines = new[] { new { categoryId = (Guid?)null, amount = -12.00m } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task R27_Amounts_must_be_whole_cents()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(account.Id, -6.555m), "amount");
    }

    [Fact]
    public async Task R25_Built_in_categories_cant_be_picked_on_a_line()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var categories = await api.CategoriesAsync();

        foreach (var builtIn in categories.Where(c => c.Role is not null))
            await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(account.Id, -5.00m, builtIn.Id), "lines");
    }

    [Fact]
    public async Task R19_Creating_again_with_the_same_id_returns_the_same_transaction()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var request = LedgerApi.NewTransaction(account.Id, -8.00m);

        await api.CreateTransactionAsync(request);
        var retried = await api.SendAsync(HttpMethod.Post, "/api/transactions", request);

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Single(await api.TransactionsAsync(account.Id), t => t.Id == request.Id);
    }

    [Fact]
    public async Task Editing_replaces_the_details_and_lines()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, shopping, restaurants) =
            (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"), await api.CategoryAsync("Restaurants"));
        var payee = await api.CreatePayeeAsync();
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -50.00m) with
        {
            Lines = [new LineInput(groceries.Id, -30.00m), new LineInput(shopping.Id, -20.00m)],
        });

        var updated = await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}", created.ToUpdate() with
        {
            Amount = -45.00m, PayeeId = payee.Id, Notes = "  Dinner  ", Lines = [new LineInput(restaurants.Id, -45.00m)],
        });

        Assert.Equal((-45.00m, payee.Id, "Dinner"), (updated.Amount, updated.PayeeId!.Value, updated.Notes));
        var line = Assert.Single(updated.Lines);
        Assert.Equal((restaurants.Id, -45.00m), (line.CategoryId!.Value, line.Amount));
        Assert.Equal(updated.Lines.Single().Id, created.Lines[0].Id);
    }

    [Fact]
    public async Task An_archived_category_can_stay_on_an_edited_transaction_but_cant_be_newly_picked()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (kept, other) = (await api.CreateCategoryAsync(), await api.CreateCategoryAsync());
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -9.00m, kept.Id));
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{kept.Id}/archive");
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{other.Id}/archive");

        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}", created.ToUpdate() with { Notes = "Still fine" });
        await api.SendRefusedAsync(HttpMethod.Put, $"/api/transactions/{created.Id}",
            created.ToUpdate() with { Lines = [new LineInput(other.Id, -9.00m)] }, "lines");
    }

    [Fact]
    public async Task R18_A_foreign_purchase_keeps_its_original_amount_and_currency()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var travel = await api.CategoryAsync("Travel");

        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -25.40m, travel.Id) with
        {
            OriginalAmount = -3700m, OriginalCurrency = "JPY",
        });

        Assert.Equal((-25.40m, -3700m, "JPY"), (created.Amount, created.OriginalAmount!.Value, created.OriginalCurrency));
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions",
            LedgerApi.NewTransaction(account.Id, -25.40m) with { OriginalAmount = -3700m }, "originalCurrency");
    }

    [Fact]
    public async Task A_deleted_transaction_is_no_longer_listed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m));

        var deleted = await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.DoesNotContain(await api.TransactionsAsync(account.Id), t => t.Id == created.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Get, $"/api/transactions/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task R20_The_opening_balance_is_changed_from_the_account_not_as_a_transaction()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 2000.00m));
        var opening = Assert.Single(await api.TransactionsAsync(account.Id));

        await api.SendRefusedAsync(HttpMethod.Put, $"/api/transactions/{opening.Id}",
            opening.ToUpdate() with { Lines = [new LineInput(LedgerApi.MiscCategoryId, 2000.00m)] }, "id");
        Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{opening.Id}")).StatusCode);
    }

    [Fact]
    public async Task R26_Transactions_in_an_archived_account_cant_be_changed_or_moved_out()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (closed, open) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var spent = await api.CreateTransactionAsync(LedgerApi.NewTransaction(closed.Id, -5.00m));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(closed.Id, 5.00m));
        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{closed.Id}/archive");

        await api.SendRefusedAsync(HttpMethod.Put, $"/api/transactions/{spent.Id}", spent.ToUpdate() with { AccountId = open.Id }, "id");
        Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{spent.Id}")).StatusCode);
    }

    [Fact]
    public async Task An_account_tracked_by_its_balance_has_no_transactions()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var retirement = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("401k"), countsAsSaving: true, TrackedBy.Balance));

        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(retirement.Id, -5.00m), "accountId");
    }

    [Fact]
    public async Task R30_New_transactions_go_to_the_end_of_their_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();

        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m));
        var second = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m));

        Assert.True(second.DayOrder > first.DayOrder);
        Assert.Equal([first.Id, second.Id], (await api.TransactionsAsync(account.Id)).Where(t => t.Date == first.Date).Select(t => t.Id));
    }

    [Fact]
    public async Task R30_Dragging_in_a_list_filtered_to_one_account_keeps_one_order_for_the_whole_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (visa, checking) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var day = new DateOnly(2027, 3, 1);
        var t1 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(visa.Id, -1.00m, date: day));
        var t2 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -2.00m, date: day));
        var t3 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -3.00m, date: day));
        var t4 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(visa.Id, -4.00m, date: day));

        // Filtered to Visa, T4 is dropped above T1
        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{t4.Id}/move", new MoveTransactionRequest(t1.Id, null));

        Assert.Equal([t4.Id, t1.Id, t2.Id, t3.Id], await DayOrderAsync(api, day, t1, t2, t3, t4));
        Assert.Equal([t4.Id, t1.Id], (await api.TransactionsAsync(visa.Id)).Where(t => t.Date == day).Select(t => t.Id));
    }

    [Fact]
    public async Task R30_A_transaction_can_be_dropped_just_after_another()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2027, 3, 2);
        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: day));
        var second = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: day));
        var third = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: day));

        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{first.Id}/move", new MoveTransactionRequest(null, second.Id));

        Assert.Equal([second.Id, first.Id, third.Id], await DayOrderAsync(api, day, first, second, third));
    }

    [Fact]
    public async Task R30_A_move_needs_a_place_and_another_transaction_to_go_next_to()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var moving = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: new DateOnly(2027, 3, 3)));
        var other = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: new DateOnly(2027, 3, 3)));
        var url = $"/api/transactions/{moving.Id}/move";

        await api.SendRefusedAsync(HttpMethod.Post, url, new MoveTransactionRequest(moving.Id, null), "beforeId");
        await api.SendRefusedAsync(HttpMethod.Post, url, new MoveTransactionRequest(null, null), "beforeId");
        await api.SendRefusedAsync(HttpMethod.Post, url, new MoveTransactionRequest(other.Id, other.Id), "beforeId");
        await api.SendRefusedAsync(HttpMethod.Post, url, new MoveTransactionRequest(Guid.NewGuid(), null), "beforeId");
    }

    [Fact]
    public async Task R30_Dragging_to_another_day_changes_the_date_and_puts_it_where_it_was_dropped()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (oldDay, newDay) = (new DateOnly(2027, 3, 5), new DateOnly(2027, 3, 6));
        var moving = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: oldDay));
        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: newDay));
        var second = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: newDay));

        var moved = await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{moving.Id}/move", new MoveTransactionRequest(second.Id, null));

        Assert.Equal(newDay, moved.Day.Single(t => t.Id == moving.Id).Date);
        Assert.Equal([first.Id, moving.Id, second.Id], await DayOrderAsync(api, newDay, first, moving, second));
        Assert.Empty(await DayOrderAsync(api, oldDay, moving));
    }

    [Fact]
    public async Task R30_Dropped_on_a_day_with_no_neighbour_it_goes_to_the_end_of_that_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var newDay = new DateOnly(2027, 3, 8);
        var already = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: newDay));
        var moving = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: new DateOnly(2027, 3, 7)));

        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{moving.Id}/move", new MoveTransactionRequest(null, null, newDay));

        Assert.Equal([already.Id, moving.Id], await DayOrderAsync(api, newDay, already, moving));
    }

    [Fact]
    public async Task R30_Undo_puts_a_moved_transaction_back_in_its_place_and_on_its_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (day, alone, newDay) = (new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 11), new DateOnly(2027, 3, 12));
        var t1 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: day));
        var t2 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: day));
        var t3 = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: day));
        var lonely = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -4.00m, date: alone));
        var there = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, date: newDay));

        var moved = await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{t2.Id}/move", new MoveTransactionRequest(there.Id, null));
        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{t2.Id}/move", moved.Undo);
        Assert.Equal([t1.Id, t2.Id, t3.Id], await DayOrderAsync(api, day, t1, t2, t3));

        // Alone on its day, it goes back by its date
        var away = await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{lonely.Id}/move", new MoveTransactionRequest(null, there.Id));
        Assert.Equal(new MoveTransactionRequest(null, null, alone), away.Undo);
        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{lonely.Id}/move", away.Undo);
        Assert.Equal([lonely.Id], await DayOrderAsync(api, alone, lonely));
    }

    [Fact]
    public async Task R30_A_transfer_moves_as_one_with_its_two_sides_together()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, visa) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var newDay = new DateOnly(2027, 3, 14);
        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -1.00m, date: newDay));
        var second = await api.CreateTransactionAsync(LedgerApi.NewTransaction(visa.Id, -2.00m, date: newDay));
        var transfer = await api.CreateTransferAsync(checking.Id, visa.Id, 50.00m, new DateOnly(2027, 3, 13));
        var (outgoing, incoming) = (transfer.Legs.Single(l => l.Amount < 0), transfer.Legs.Single(l => l.Amount > 0));

        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{incoming.Id}/move", new MoveTransactionRequest(null, first.Id));

        Assert.Equal([first.Id, incoming.Id, outgoing.Id, second.Id], await DayOrderAsync(api, newDay, first, second, outgoing, incoming));
        var moved = await api.GetFromJsonAsync<TransferResponse>($"/api/transfers/{transfer.Id}", LedgerApi.Json);
        Assert.Equal(newDay, moved!.Date);
        Assert.All(moved.Legs, l => Assert.Equal(newDay, l.Date));

        // Dropped next to either side, another transaction goes around both
        await api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{second.Id}/move", new MoveTransactionRequest(outgoing.Id, null));
        Assert.Equal([first.Id, second.Id, incoming.Id, outgoing.Id], await DayOrderAsync(api, newDay, first, second, outgoing, incoming));
    }

    [Fact]
    public async Task R30_Opening_balances_and_archived_accounts_keep_their_dates_when_dragged()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100.00m));
        var opening = Assert.Single(await api.TransactionsAsync(account.Id));
        var elsewhere = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: new DateOnly(2027, 3, 15)));
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/transactions/{opening.Id}/move", new MoveTransactionRequest(elsewhere.Id, null), "id");

        var closed = await api.CreateAccountAsync();
        var old = await api.CreateTransactionAsync(LedgerApi.NewTransaction(closed.Id, -2.00m, date: new DateOnly(2027, 3, 16)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(closed.Id, 2.00m, date: new DateOnly(2027, 3, 16)));
        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{closed.Id}/archive");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/transactions/{old.Id}/move", new MoveTransactionRequest(elsewhere.Id, null), "id");
    }

    // The order of the given transactions in the all-accounts list for that day
    private static async Task<List<Guid>> DayOrderAsync(HttpClient api, DateOnly day, params TransactionResponse[] transactions)
    {
        var all = await api.GetFromJsonAsync<List<TransactionResponse>>($"/api/transactions?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}", LedgerApi.Json);
        return all!.Select(t => t.Id).Where(id => transactions.Any(t => t.Id == id)).ToList();
    }

    [Fact]
    public async Task R30_Changing_the_date_moves_it_to_the_end_of_the_new_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var newDay = new DateOnly(2027, 1, 11);
        var moving = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m));
        var alreadyThere = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: newDay));

        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{moving.Id}", moving.ToUpdate() with { Date = newDay });

        Assert.Equal([alreadyThere.Id, moving.Id], (await api.TransactionsAsync(account.Id)).Where(t => t.Date == newDay).Select(t => t.Id));
    }
}
