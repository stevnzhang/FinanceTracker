using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Reporting.Domain;
using FinanceTracker.Api.Modules.Reporting.Features.SpendingReport;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Reporting;

public class SpendingReportTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static DateOnly Day(int month, int day = 1) => new(2027, month, day);

    private const PeriodKind Month = PeriodKind.Month;

    private static Task<SpendingReportResponse> ReportAsync(HttpClient api, PeriodKind by, DateOnly day, DateOnly today, bool includeBills = true) =>
        api.SendOkAsync<SpendingReportResponse>(HttpMethod.Get,
            $"/api/reports/spending?by={by}&day={day:yyyy-MM-dd}&today={today:yyyy-MM-dd}&includeBills={(includeBills ? "true" : "false")}");

    private static Task<SpendingReportResponse> RangeAsync(HttpClient api, DateOnly from, DateOnly to, DateOnly today) =>
        api.SendOkAsync<SpendingReportResponse>(HttpMethod.Get,
            $"/api/reports/spending?day={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&today={today:yyyy-MM-dd}&includeBills=true");

    private static async Task IgnoreAsync(IServiceProvider services, Guid id, IgnoredFrom from)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Set<Transaction>().SingleAsync(t => t.Id == id)).Ignore(from);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task R65_The_test_ledger_splits_into_bills_and_spending_with_shares_of_what_is_shown()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var ledger = await TestLedgerTests.BuildAsync(api);
        var names = ledger.CategoryNames;

        var all = await ReportAsync(api, Month, Day(1), Day(1, 31));
        var withoutBills = await ReportAsync(api, Month, Day(1), Day(1, 31), includeBills: false);

        Assert.Equal((6000.00m, 1800.00m, 181.90m, 500.00m, 1981.90m), (all.Income, all.Bills, all.Spending, all.Saved, all.Total));
        Assert.Equal(181.90m, withoutBills.Total);
        Assert.Equal(["Rent", "Restaurants", "Shopping", "Cash spending", "Travel"], all.Categories.Select(c => names[c.CategoryId!.Value]));
        Assert.Equal(1800.00m / 1981.90m, all.Categories[0].Share!.Value, 6);
        Assert.Equal(["Restaurants", "Shopping", "Cash spending", "Travel"], withoutBills.Categories.Select(c => names[c.CategoryId!.Value]));
        Assert.Equal(66.50m / 181.90m, withoutBills.Categories[0].Share!.Value, 6);
        Assert.Equal((0, 0, 2), (all.UncategorizedCount, all.IgnoredCount, all.TransferCount));
    }

    [Fact]
    public async Task R65_A_change_compares_with_the_period_just_before()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (food, shop) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        Task Spend(DateOnly day, decimal amount, Guid category) =>
            api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, day));
        await Spend(Day(1, 5), -40.00m, food);
        await Spend(Day(1, 20), -100.00m, food);
        await Spend(Day(2, 3), -60.00m, food);
        // Money back leaves nothing to take a share or a percent of
        await Spend(Day(1, 6), 10.00m, shop);
        await Spend(Day(2, 4), -5.00m, shop);

        async Task<SpendingCategory> Food(PeriodKind by, DateOnly day, DateOnly today) =>
            Assert.Single((await ReportAsync(api, by, day, today)).Categories, c => c.CategoryId == food);

        // The current month up to today, against Jan 1 to 10
        Assert.Equal(0.5m, (await Food(Month, Day(2, 10), Day(2, 10))).Change);
        // A whole month against the month before: 60 against 140
        Assert.Equal((60.00m - 140.00m) / 140.00m, (await Food(Month, Day(2), Day(3, 15))).Change!.Value, 6);
        // Today is the month's last day, so it is whole
        Assert.Equal((60.00m - 140.00m) / 140.00m, (await Food(Month, Day(2), Day(2, 28))).Change!.Value, 6);
        // Sunday Jan 17 to 23 against Jan 10 to 16, which hold nothing
        Assert.Null((await Food(PeriodKind.Week, Day(1, 20), Day(3, 15))).Change);
        await Spend(Day(1, 10), -50.00m, food);
        await Spend(Day(1, 16), -25.00m, food);
        // The whole week against both, but up to Wednesday only against the Sunday
        Assert.Equal(25.00m / 75.00m, (await Food(PeriodKind.Week, Day(1, 20), Day(3, 15))).Change!.Value, 6);
        Assert.Equal(1m, (await Food(PeriodKind.Week, Day(1, 20), Day(1, 20))).Change);
        // This year up to Feb 10 against last year up to Feb 10
        await Spend(new(2026, 2, 10), -110.00m, food);
        await Spend(new(2026, 2, 11), -500.00m, food);
        Assert.Equal(1.5m, (await Food(PeriodKind.Year, Day(1), Day(2, 10))).Change);
        var january = await ReportAsync(api, Month, Day(1), Day(3, 15));
        var refunded = Assert.Single(january.Categories, c => c.CategoryId == shop);
        Assert.Equal((-10.00m, null), (refunded.Amount, refunded.Share));
        // Earlier money back is no base for a percent
        Assert.Null(Assert.Single((await ReportAsync(api, Month, Day(2), Day(3, 15))).Categories, c => c.CategoryId == shop).Change);
    }

    [Fact]
    public async Task R65_The_total_changes_with_what_is_shown()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (rent, food, shop) = ((await api.CategoryAsync("Rent")).Id, (await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        // Shopping has nothing in February, but still counts in January's total
        foreach (var (day, amount, category) in new[] { (Day(1, 2), -900.00m, rent), (Day(1, 5), -60.00m, food), (Day(1, 6), -40.00m, shop), (Day(2, 2), -900.00m, rent), (Day(2, 3), -75.00m, food) })
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, day));

        Assert.Equal(-0.025m, (await ReportAsync(api, Month, Day(2), Day(3, 15))).TotalChange);
        Assert.Equal(-0.25m, (await ReportAsync(api, Month, Day(2), Day(3, 15), includeBills: false)).TotalChange);
        // Nothing before January to compare with
        Assert.Null((await ReportAsync(api, Month, Day(1), Day(3, 15))).TotalChange);
    }

    [Fact]
    public async Task R65_Each_week_month_and_year_has_its_income_and_all_its_spending()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        Task<List<SpendingPeriod>> PeriodsAsync(PeriodKind by, DateOnly today) =>
            api.SendOkAsync<List<SpendingPeriod>>(HttpMethod.Get, $"/api/reports/spending/periods?by={by}&today={today:yyyy-MM-dd}");
        Assert.Empty(await PeriodsAsync(PeriodKind.Week, Day(1, 20)));
        var account = await api.CreateAccountAsync();
        var (rent, food, pay) = ((await api.CategoryAsync("Rent")).Id, (await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Paycheck")).Id);
        async Task<Guid> Add(DateOnly day, decimal amount, Guid category) =>
            (await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, day))).Id;
        // Jan 2 is a Saturday and Jan 3 a Sunday
        await Add(new(2026, 12, 31), -5.00m, food);
        await Add(Day(1, 2), -900.00m, rent);
        await Add(Day(1, 3), 1000.00m, pay);
        await Add(Day(1, 19), -30.00m, food);
        await Add(Day(1, 21), -70.00m, food);
        await IgnoreAsync(app.Services, await Add(Day(1, 19), -400.00m, food), IgnoredFrom.Everything);

        var weeks = await PeriodsAsync(PeriodKind.Week, Day(1, 20));
        var months = await PeriodsAsync(PeriodKind.Month, Day(1, 20));
        var years = await PeriodsAsync(PeriodKind.Year, Day(1, 20));

        var from = weeks.FindIndex(w => w.From == new DateOnly(2026, 12, 27));
        Assert.Equal(
            [
                new(new(2026, 12, 27), Day(1, 2), 0, 905.00m), new(Day(1, 3), Day(1, 9), 1000.00m, 0),
                new(Day(1, 10), Day(1, 16), 0, 0), new(Day(1, 17), Day(1, 20), 0, 30.00m),
            ], weeks.Skip(from));
        Assert.Equal(new SpendingPeriod(Day(1), Day(1, 20), 1000.00m, 930.00m), months[^1]);
        Assert.Equal((new DateOnly(2026, 12, 1), 5.00m), (months[^2].From, months[^2].Spending));
        Assert.Equal([5.00m, 930.00m], years.TakeLast(2).Select(y => y.Spending));
        // The bars and the figures under them agree
        var report = await ReportAsync(api, PeriodKind.Week, Day(1), Day(1, 20));
        Assert.Equal((weeks[from].From, weeks[from].To, weeks[from].Spending), (report.From, report.To, report.Bills + report.Spending));
    }

    [Fact]
    public async Task R65_Picked_dates_add_up_without_a_change()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var food = (await api.CategoryAsync("Groceries")).Id;
        foreach (var (day, amount) in new[] { (Day(1, 5), -40.00m), (Day(1, 20), -100.00m), (Day(2, 3), -60.00m), (Day(2, 4), -7.00m) })
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, food, day));

        var spanning = await RangeAsync(api, Day(1, 20), Day(2, 3), Day(3, 15));
        Assert.Equal((Day(1, 20), Day(2, 3), 160.00m), (spanning.From, spanning.To, spanning.Total));
        Assert.Equal((null, null), (spanning.TotalChange, Assert.Single(spanning.Categories).Change));
        // Not even when they are a whole month
        Assert.Null((await RangeAsync(api, Day(2), Day(2, 28), Day(3, 15))).TotalChange);

        using var backwards = await api.GetAsync("/api/reports/spending?day=2027-02-05&to=2027-02-01&today=2027-03-15&includeBills=true");
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, backwards.StatusCode);
    }

    [Fact]
    public async Task R65_Shares_leave_out_a_category_with_money_back()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (food, trips, shop) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Travel")).Id, (await api.CategoryAsync("Shopping")).Id);
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -60.00m, food, Day(1, 5)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -40.00m, trips, Day(1, 6)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, 30.00m, shop, Day(1, 7)));

        var report = await ReportAsync(api, Month, Day(1), Day(1, 31));

        // The total still nets the money back
        Assert.Equal(70.00m, report.Total);
        Assert.Equal([(food, 0.6m), (trips, 0.4m), (shop, null)], report.Categories.Select(c => (c.CategoryId!.Value, c.Share)));
    }

    [Fact]
    public async Task R65_Uncategorized_ignored_and_transfers_are_counted_apart()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var (account, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var food = (await api.CategoryAsync("Groceries")).Id;
        var unsorted = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -15.00m, food, Day(1, 5)));
        // Only a bank or a file can leave a line without a category
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
                .ExecuteSqlAsync($"""UPDATE "TransactionLines" SET "CategoryId" = NULL WHERE "TransactionId" = {unsorted.Id}""");
        var hidden = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -40.00m, food, Day(1, 6)));
        await IgnoreAsync(app.Services, hidden.Id, IgnoredFrom.Everything);
        await api.CreateTransferAsync(account.Id, other.Id, 25.00m, Day(1, 7));

        var report = await ReportAsync(api, Month, Day(1), Day(1, 31));

        Assert.Equal((1, 15.00m), (report.UncategorizedCount, report.UncategorizedAmount));
        Assert.Equal((1, 40.00m), (report.IgnoredCount, report.IgnoredAmount));
        Assert.Equal(1, report.TransferCount);
        Assert.Equal(15.00m, report.Total);
    }

    [Fact]
    public async Task R65_Home_and_Spending_show_the_same_income_and_spending_for_a_month()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        await TestLedgerTests.BuildAsync(api);
        var account = (await api.CreateAccountAsync()).Id;
        var food = (await api.CategoryAsync("Groceries")).Id;
        var budget = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -20.00m, food, Day(1, 6)));
        var hidden = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -40.00m, food, Day(1, 7)));
        await IgnoreAsync(app.Services, budget.Id, IgnoredFrom.Budget);
        await IgnoreAsync(app.Services, hidden.Id, IgnoredFrom.Everything);

        var home = await api.SummaryAsync(Day(1), Day(1, 31));
        var spending = await ReportAsync(api, Month, Day(1), Day(1, 31));

        Assert.Equal((home.Income, home.FixedSpending, home.FlexibleSpending, home.Saved),
            (spending.Income, spending.Bills, spending.Spending, spending.Saved));
        Assert.Equal(home.Spending, spending.Total);
    }

    [Fact]
    public async Task R66_The_largest_purchases_leave_out_refunds_transfers_and_ignored_charges()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var (account, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var (rent, food, shop) = ((await api.CategoryAsync("Rent")).Id, (await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        async Task<Guid> Spend(int day, decimal amount, Guid category) =>
            (await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, Day(1, day)))).Id;
        var bill = await Spend(1, -900.00m, rent);
        var split = (await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -70.00m, food, Day(1, 2)) with
        {
            Lines = [new LineInput(food, -30.00m), new LineInput(shop, -40.00m)],
        })).Id;
        var medium = await Spend(3, -60.00m, food);
        var small = await Spend(4, -50.00m, food);
        await Spend(5, -10.00m, food);
        await Spend(6, 500.00m, shop);
        await IgnoreAsync(app.Services, await Spend(7, -800.00m, shop), IgnoredFrom.Everything);
        await api.CreateTransferAsync(account.Id, other.Id, 700.00m, Day(1, 8));

        var all = await ReportAsync(api, Month, Day(1), Day(1, 31));
        var withoutBills = await ReportAsync(api, Month, Day(1), Day(1, 31), includeBills: false);

        Assert.Equal([(bill, 900.00m), (split, 70.00m), (medium, 60.00m)], all.Largest.Select(l => (l.TransactionId, l.Amount)));
        Assert.Equal([(split, 70.00m), (medium, 60.00m), (small, 50.00m)], withoutBills.Largest.Select(l => (l.TransactionId, l.Amount)));
        Assert.Equal((true, shop), (withoutBills.Largest[0].IsSplit, withoutBills.Largest[0].CategoryId));
    }

    [Fact]
    public async Task R74_Frequent_spend_lists_payees_with_three_or_more_purchases()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (rent, food, shop) = ((await api.CategoryAsync("Rent")).Id, (await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        var (cafe, market, landlord, twice) = ((await api.CreatePayeeAsync()).Id, (await api.CreatePayeeAsync()).Id, (await api.CreatePayeeAsync()).Id, (await api.CreatePayeeAsync()).Id);
        async Task<Guid> Spend(DateOnly day, decimal amount, Guid? payee, Guid category) =>
            (await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, day) with { PayeeId = payee })).Id;
        var cafeVisits = new List<Guid>();
        foreach (var (day, amount) in new[] { (2, -4.00m), (3, -5.00m), (4, -6.00m), (5, -6.00m) })
            cafeVisits.Add(await Spend(Day(1, day), amount, cafe, food));
        // A split is one purchase
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -50.00m, food, Day(1, 6)) with
        {
            PayeeId = market,
            Lines = [new LineInput(food, -30.00m), new LineInput(shop, -20.00m)],
        });
        await Spend(Day(1, 7), -30.00m, market, food);
        await Spend(Day(1, 8), -20.00m, market, food);
        for (var day = 9; day < 12; day++)
            await Spend(Day(1, day), -900.00m, landlord, rent);
        // Two purchases, then a refund, an ignored one, one in another month and three without a payee, none of which count
        await Spend(Day(1, 12), -70.00m, twice, shop);
        await Spend(Day(1, 13), -70.00m, twice, shop);
        await Spend(Day(1, 14), 70.00m, twice, shop);
        await IgnoreAsync(app.Services, await Spend(Day(1, 15), -70.00m, twice, shop), IgnoredFrom.Everything);
        await Spend(Day(2, 1), -70.00m, twice, shop);
        for (var day = 16; day < 19; day++)
            await Spend(Day(1, day), -8.00m, null, food);
        await Spend(Day(1, 20), 3.00m, cafe, food);
        await IgnoreAsync(app.Services, await Spend(Day(1, 21), -99.00m, cafe, food), IgnoredFrom.Everything);

        var all = await ReportAsync(api, Month, Day(1), Day(1, 31));
        var withoutBills = await ReportAsync(api, Month, Day(1), Day(1, 31), includeBills: false);

        // Most often first, then the larger total
        Assert.Equal([new(cafe, 4, 5.25m, 21.00m), new(landlord, 3, 900.00m, 2700.00m), new(market, 3, 33.33m, 100.00m)], all.Frequent);
        Assert.Equal([cafe, market], withoutBills.Frequent.Select(f => f.PayeeId));

        // A row's list holds exactly what the row counted
        Task<TransactionPage> PurchasesAsync(Guid payee, string more = "") =>
            api.SendOkAsync<TransactionPage>(HttpMethod.Get, $"/api/transactions/search?from=2027-01-01&to=2027-01-31&purchasesFrom={payee}{more}");
        Assert.Equal(cafeVisits.Order(), (await PurchasesAsync(cafe)).Items.Select(t => t.Id).Order());
        Assert.Equal(3, (await PurchasesAsync(market)).Items.Count);
        Assert.Equal((3, 0), ((await PurchasesAsync(landlord)).Items.Count, (await PurchasesAsync(landlord, "&isFixed=false")).Items.Count));
    }

    [Fact]
    public async Task R77_A_tags_amount_is_the_net_spending_of_its_parts_and_a_part_counts_under_each()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (trip, birthday, unused) = (await api.CreateTagAsync(), await api.CreateTagAsync(), await api.CreateTagAsync());
        var (food, shop, rent) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id, (await api.CategoryAsync("Rent")).Id);
        var income = (await api.CategoriesAsync()).First(c => c.Kind == CategoryKind.Income).Id;
        async Task<Guid> Spend(decimal amount, Guid category, params Guid[] tags) =>
            (await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, Day(1, 5)) with { Lines = [new(category, amount, tags)] })).Id;
        await Spend(-100.00m, food, trip.Id);
        await Spend(-60.00m, shop, trip.Id, birthday.Id);
        // A split part counts alone, and a refund lowers the tag
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -30.00m, food, Day(1, 6)) with
        {
            Lines = [new(food, -10.00m, [trip.Id]), new(shop, -20.00m, [])],
        });
        await Spend(5.00m, shop, trip.Id);
        await Spend(-200.00m, rent, birthday.Id);
        await Spend(50.00m, income, unused.Id);
        await IgnoreAsync(app.Services, await Spend(-70.00m, food, unused.Id), IgnoredFrom.Everything);
        var gone = await api.CreateTagAsync();
        await Spend(-1.00m, food, gone.Id);
        await api.SendAsync(HttpMethod.Delete, $"/api/tags/{gone.Id}");

        var all = await ReportAsync(api, Month, Day(1), Day(1, 31));
        var withoutBills = await ReportAsync(api, Month, Day(1), Day(1, 31), includeBills: false);

        Assert.Equal([new SpendingTag(birthday.Id, 260.00m, 2), new SpendingTag(trip.Id, 165.00m, 4)], all.Tags);
        Assert.Equal([new SpendingTag(trip.Id, 165.00m, 4), new SpendingTag(birthday.Id, 60.00m, 1)], withoutBills.Tags);
    }
}
