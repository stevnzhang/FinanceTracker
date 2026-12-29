using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Ledger;

public class SearchTransactionsTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<TransactionPage> SearchAsync(HttpClient api, string query) =>
        (await api.GetFromJsonAsync<TransactionPage>($"/api/transactions/search?{query}", LedgerApi.Json))!;

    private static DateOnly January(int day) => new(2027, 1, day);

    [Fact]
    public async Task R37_A_category_filter_counts_only_the_matching_line_of_a_split()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, shopping) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -80.00m) with
        {
            Lines = [new(groceries.Id, -50.00m), new(shopping.Id, -30.00m)],
        });

        var totals = await api.SendOkAsync<TransactionTotals>(HttpMethod.Get, $"/api/transactions/search/totals?accountId={account.Id}&categoryId={shopping.Id}");

        Assert.Equal(new TransactionTotals(1, 30.00m, 0m), totals);
    }

    [Fact]
    public async Task R65_The_ignored_filter_shows_only_what_is_ignored_from_everything()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var groceries = (await api.CategoryAsync("Groceries")).Id;
        async Task<Guid> Add(IgnoredFrom from)
        {
            var id = (await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m, groceries))).Id;
            await using var db = fixture.CreateDb();
            (await db.Set<Transaction>().SingleAsync(t => t.Id == id)).Ignore(from);
            await db.SaveChangesAsync();
            return id;
        }
        await Add(IgnoredFrom.None);
        await Add(IgnoredFrom.Budget);
        var hidden = await Add(IgnoredFrom.Everything);

        var page = await SearchAsync(api, $"accountId={account.Id}&type=Spending&ignored=true");

        Assert.Equal([hidden], page.Items.Select(t => t.Id));
    }

    [Fact]
    public async Task R65_The_uncategorized_filter_shows_and_adds_up_lines_without_a_category()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (groceries, shopping) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Shopping"));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m, groceries.Id));
        var split = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -80.00m) with
        {
            Lines = [new(groceries.Id, -50.00m), new(shopping.Id, -30.00m)],
        });
        // Only a bank or a file can leave a line without a category
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
                .ExecuteSqlAsync($"""UPDATE "TransactionLines" SET "CategoryId" = NULL WHERE "TransactionId" = {split.Id} AND "CategoryId" = {shopping.Id}""");
        // What is ignored from everything needs no category
        var hidden = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, groceries.Id));
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Set<Transaction>().SingleAsync(t => t.Id == hidden.Id)).Ignore(IgnoredFrom.Everything);
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlAsync($"""UPDATE "TransactionLines" SET "CategoryId" = NULL WHERE "TransactionId" = {hidden.Id}""");
        }

        var page = await SearchAsync(api, "uncategorized=true");
        var totals = await api.SendOkAsync<TransactionTotals>(HttpMethod.Get, "/api/transactions/search/totals?uncategorized=true");

        Assert.Equal([split.Id], page.Items.Select(t => t.Id));
        Assert.Equal(new TransactionTotals(1, 30.00m, 0m), totals);
    }

    [Fact]
    public async Task R30_The_list_shows_the_newest_day_first_and_each_day_in_its_saved_order()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var a = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: January(10)));
        var b = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -2.00m, date: January(12)));
        var c = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: January(12)));
        var d = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -4.00m, date: January(11)));

        var page = await SearchAsync(api, $"accountId={account.Id}&from=2027-01-01");

        Assert.Equal([b.Id, c.Id, d.Id, a.Id], page.Items.Select(t => t.Id));
        Assert.Null(page.Next);
    }

    [Fact]
    public async Task Filters_narrow_the_list_by_dates_category_and_type()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (groceries, paycheck) = (await api.CategoryAsync("Groceries"), await api.CategoryAsync("Paycheck"));
        var food = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m, groceries.Id, January(5)));
        var pay = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, 100.00m, paycheck.Id, January(6)));
        var later = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -20.00m, date: January(20)));
        var shown = async (string query) => (await SearchAsync(api, $"accountId={account.Id}&{query}")).Items.Select(t => t.Id);

        Assert.Equal([pay.Id, food.Id], await shown("from=2027-01-01&to=2027-01-10"));
        Assert.Equal([food.Id], await shown($"categoryId={groceries.Id}"));
        Assert.Equal([pay.Id], await shown("type=Income"));
        Assert.Equal([later.Id, food.Id], await shown("type=Spending"));
    }

    [Fact]
    public async Task Search_finds_part_of_a_payee_or_the_notes_or_an_exact_amount()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var payee = await api.CreatePayeeAsync();
        var byPayee = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m) with { PayeeId = payee.Id });
        var byNotes = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -6.00m) with { Notes = "Birthday gift for Sam" });
        var byAmount = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -42.17m));
        var found = async (string q) => (await SearchAsync(api, $"accountId={account.Id}&q={Uri.EscapeDataString(q)}")).Items.Select(t => t.Id);

        Assert.Equal([byPayee.Id], await found(payee.Name[2..].ToUpperInvariant()));
        Assert.Equal([byNotes.Id], await found("GIFT"));
        Assert.Equal([byAmount.Id], await found("$42.17"));
        Assert.Empty(await found("42.1"));
        Assert.Empty(await found("%"));
    }

    [Fact]
    public async Task A_transfer_between_two_tracked_accounts_is_one_row_unless_an_account_is_chosen()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var checking = await api.CreateAccountAsync();
        var visa = await api.CreateAccountAsync();
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount("Savings", countsAsSaving: true, TrackedBy.Balance));
        await api.CreateTransferAsync(checking.Id, visa.Id, 200.00m, January(25));
        await api.CreateTransferAsync(checking.Id, savings.Id, 500.00m, January(16));

        var all = await SearchAsync(api, "from=2027-01-01");
        var intoVisa = await SearchAsync(api, $"from=2027-01-01&accountId={visa.Id}");

        Assert.Equal([(checking.Id, visa.Id, -200.00m), (checking.Id, savings.Id, -500.00m)],
            all.Items.Select(t => (t.AccountId, t.TransferAccountId!.Value, t.Amount)));
        Assert.Equal([(visa.Id, checking.Id, 200.00m)], intoVisa.Items.Select(t => (t.AccountId, t.TransferAccountId!.Value, t.Amount)));
    }

    [Fact]
    public async Task Sorting_by_amount_orders_by_size_in_or_out()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        foreach (var amount in new[] { -5.00m, 50.00m, -20.00m })
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount));
        var amounts = async (string sort) => (await SearchAsync(api, $"accountId={account.Id}&from=2027-01-01&sort={sort}")).Items.Select(t => t.Amount);

        Assert.Equal([50.00m, -20.00m, -5.00m], await amounts("AmountHighToLow"));
        Assert.Equal([-5.00m, -20.00m, 50.00m], await amounts("AmountLowToHigh"));
    }

    [Fact]
    public async Task A_long_list_loads_a_page_at_a_time()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        for (var day = 1; day <= 3; day++)
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: January(day)));

        var first = await SearchAsync(api, $"accountId={account.Id}&from=2027-01-01&limit=2");
        var second = await SearchAsync(api, $"accountId={account.Id}&from=2027-01-01&limit=2&offset={first.Next}");

        Assert.Equal([January(3), January(2)], first.Items.Select(t => t.Date));
        Assert.Equal(2, first.Next);
        Assert.Equal([January(1)], second.Items.Select(t => t.Date));
        Assert.Null(second.Next);
    }

    [Fact]
    public async Task An_end_date_before_the_start_date_is_refused()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var response = await api.GetAsync("/api/transactions/search/totals?from=2027-02-01&to=2027-01-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
