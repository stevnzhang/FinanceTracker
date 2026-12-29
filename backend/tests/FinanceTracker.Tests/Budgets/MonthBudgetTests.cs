using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Modules.Budgets.Features.BudgetDetail;
using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Api.Modules.Budgets.Features.MonthBudget;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Budgets;

public class MonthBudgetTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static DateOnly Day(int month, int day = 1) => new(2027, month, day);

    private static DateOnly ThisMonth
    {
        get
        {
            var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
            return new DateOnly(today.Year, today.Month, 1);
        }
    }

    /// <summary>A ledger of its own, since budget totals cover every account</summary>
    private sealed class Ledger : IAsyncDisposable
    {
        public required WebApplicationFactory<Program> App { get; init; }
        public required HttpClient Api { get; init; }
        public Guid Account { get; init; }

        public async Task<Guid> CategoryAsync(CategoryKind kind = CategoryKind.Expense, bool isFixed = false) =>
            (await Api.CreateCategoryAsync(LedgerApi.NewCategory(kind: kind, isFixed: isFixed))).Id;

        public async Task<TransactionResponse> AddAsync(decimal amount, Guid? category, DateOnly day)
        {

            var created = await Api.CreateTransactionAsync(LedgerApi.NewTransaction(Account, amount, category ?? await CategoryAsync(), day));
            // Only a bank charge is ever Uncategorized, so blank the line directly
            if (category is null)
            {
                using var scope = App.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var line = await db.Set<TransactionLine>().SingleAsync(l => l.TransactionId == created.Id);
                db.Entry(line).Property(l => l.CategoryId).CurrentValue = null;
                await db.SaveChangesAsync();
            }
            return created;
        }

        /// <summary>Saves rows for any month, which the API only does for the current one</summary>
        public async Task StoreAsync(params object[] rows)
        {
            using var scope = App.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AddRange(rows);
            await db.SaveChangesAsync();
        }

        public Task<MonthBudgetResponse> BudgetAsync(DateOnly month, DateOnly today) =>
            Api.SendOkAsync<MonthBudgetResponse>(HttpMethod.Get, $"/api/budgets/month?month={month:yyyy-MM-dd}&today={today:yyyy-MM-dd}");

        public Task<LimitChange> SetAsync(BudgetKind kind, decimal? amount) =>
            Api.SendOkAsync<LimitChange>(HttpMethod.Put, $"/api/budgets/amounts/{kind}", new SetBudgetAmountRequest(amount));

        public async ValueTask DisposeAsync()
        {
            Api.Dispose();
            await App.DisposeAsync();
        }
    }

    private async Task<Ledger> LedgerAsync()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        return new Ledger { App = app, Api = api, Account = (await api.CreateAccountAsync()).Id };
    }

    private static BudgetAmount Amount(BudgetKind kind, decimal amount, DateOnly? month = null) =>
        new() { Id = Guid.NewGuid(), Kind = kind, Month = month ?? Day(1), Amount = amount };

    private static CategoryLimit Limit(Guid category, decimal amount) =>
        new() { Id = Guid.NewGuid(), CategoryId = category, Month = Day(1), Amount = amount };

    [Fact]
    public async Task R67_An_amount_nobody_set_is_the_average_of_the_last_six_full_months()
    {
        await using var ledger = await LedgerAsync();
        var (pay, rent) = (await ledger.CategoryAsync(CategoryKind.Income), await ledger.CategoryAsync(isFixed: true));
        var (other, limited) = (await ledger.CategoryAsync(), await ledger.CategoryAsync());
        await ledger.StoreAsync(Limit(limited, 50.00m));
        // January is the seventh month back, so it counts for nothing
        await ledger.AddAsync(100000.00m, pay, Day(1, 5));
        await ledger.AddAsync(-9999.00m, rent, Day(1, 6));
        for (var month = 2; month <= 7; month++)
        {
            await ledger.AddAsync(6000.00m, pay, Day(month, 5));
            await ledger.AddAsync(-1800.00m, rent, Day(month, 6));
            await ledger.AddAsync(-500.00m, limited, Day(month, 7));
        }
        await ledger.AddAsync(-60.00m, other, Day(3, 8));
        await ledger.AddAsync(-40.00m, null, Day(4, 8));

        var budget = await ledger.BudgetAsync(Day(8), Day(8, 15));

        Assert.Equal(new BudgetLine(6000.00m, true, 0m, 6000.00m), budget.Income);
        Assert.Equal(new BudgetLine(1800.00m, true, 0m, 1800.00m), budget.Bills);
        // 85% of income less bills, and the limit comes out of that
        Assert.Equal((3300.00m, 900.00m), (budget.SpendingBudget, budget.LeftForSavings));
        Assert.Equal(new BudgetLine(3250.00m, true, 0m, 3250.00m, 191.17m), budget.EverythingElse);
    }

    [Fact]
    public async Task R67_With_no_full_month_an_amount_is_empty_until_set()
    {
        await using var ledger = await LedgerAsync();
        await ledger.AddAsync(-40.00m, null, Day(1, 8));

        var budget = await ledger.BudgetAsync(Day(1), Day(1, 15));

        Assert.Equal(new BudgetLine(null, false, 40.00m, null), budget.EverythingElse);
        Assert.Null(budget.Income.Budgeted);
        Assert.Null(budget.Bills.Budgeted);
        Assert.Equal((null, null, null, null), (budget.SpendingBudget, budget.LeftToSpend, budget.PerDay, budget.LeftForSavings));
    }

    [Fact]
    public async Task R67_Changing_this_month_leaves_last_month_as_it_was_and_can_be_undone()
    {
        await using var ledger = await LedgerAsync();
        var (now, last) = (ThisMonth, ThisMonth.AddMonths(-1));
        await ledger.StoreAsync(Amount(BudgetKind.Income, 5000.00m, ThisMonth.AddMonths(-2)));
        async Task<decimal?> IncomeAsync(DateOnly month) => (await ledger.BudgetAsync(month, now)).Income.Budgeted;

        var first = await ledger.SetAsync(BudgetKind.Income, 6000.00m);
        var second = await ledger.SetAsync(BudgetKind.Income, 6500.00m);

        Assert.Equal((false, 5000.00m), (first.HadRow, first.Previous));
        Assert.Equal((true, 6000.00m), (second.HadRow, second.Previous));
        Assert.Equal(6500.00m, await IncomeAsync(now));
        Assert.Equal(5000.00m, await IncomeAsync(last));

        // No amount goes back to the estimate, which an empty ledger doesn't have
        await ledger.SetAsync(BudgetKind.Income, null);
        Assert.Null(await IncomeAsync(now));
        Assert.Equal(5000.00m, await IncomeAsync(last));

        Assert.True((await ledger.Api.SendAsync(HttpMethod.Delete, "/api/budgets/amounts/Income")).IsSuccessStatusCode);
        Assert.Equal(5000.00m, await IncomeAsync(now));
    }

    [Fact]
    public async Task R67_A_new_limit_comes_out_of_everything_else_and_removing_it_gives_it_back()
    {
        await using var ledger = await LedgerAsync();
        var (food, trips) = (await ledger.CategoryAsync(), await ledger.CategoryAsync());
        await ledger.StoreAsync(Amount(BudgetKind.Spending, 400.00m, ThisMonth.AddMonths(-1)));
        Task LimitAsync(Guid category, decimal? amount) => ledger.Api.SendOkAsync<LimitChange>(HttpMethod.Put, $"/api/budgets/{category}", new SetLimitRequest(amount));
        async Task<(decimal?, decimal?)> NowAsync(int back = 0)
        {
            var budget = await ledger.BudgetAsync(ThisMonth.AddMonths(-back), ThisMonth);
            return (budget.EverythingElse.Budgeted, budget.SpendingBudget);
        }

        await LimitAsync(food, 100.00m);
        Assert.Equal((300.00m, 400.00m), await NowAsync());
        Assert.Equal((400.00m, 400.00m), await NowAsync(back: 1));

        // Past what is there, nothing is left of it and the limits are the budget
        await LimitAsync(trips, 350.00m);
        Assert.Equal((0m, 450.00m), await NowAsync());

        await LimitAsync(trips, null);
        Assert.Equal((300.00m, 400.00m), await NowAsync());

        var change = await ledger.Api.SendOkAsync<LimitChange>(HttpMethod.Put, "/api/budgets/everything-else", new SetBudgetAmountRequest(500.00m));
        Assert.Equal((500.00m, 600.00m), await NowAsync());
        Assert.Equal((false, 400.00m), (change.HadRow, change.Previous));

        Assert.True((await ledger.Api.SendAsync(HttpMethod.Delete, "/api/budgets/amounts/Spending")).IsSuccessStatusCode);
        Assert.Equal((300.00m, 400.00m), await NowAsync());
    }

    [Fact]
    public async Task R67_Bills_past_85_percent_of_income_leave_nothing_to_spend()
    {
        await using var ledger = await LedgerAsync();
        await ledger.StoreAsync(Amount(BudgetKind.Income, 1000.00m), Amount(BudgetKind.Bills, 900.00m));

        var budget = await ledger.BudgetAsync(Day(1), Day(1, 15));

        Assert.Equal((0m, 100.00m), (budget.SpendingBudget, budget.LeftForSavings));
    }

    [Fact]
    public async Task R67_Amounts_may_be_nothing_but_not_below_or_part_of_a_cent()
    {
        await using var ledger = await LedgerAsync();

        await ledger.SetAsync(BudgetKind.Income, 0m);
        await ledger.SetAsync(BudgetKind.Bills, 0m);

        foreach (var (path, amount) in new[] { ("everything-else", -1m), ("amounts/Income", -1m), ("amounts/Bills", 1.005m) })
            await ledger.Api.SendRefusedAsync(HttpMethod.Put, $"/api/budgets/{path}", new SetBudgetAmountRequest(amount), "amount");
    }

    [Fact]
    public async Task R68_A_limit_on_a_fixed_cost_is_not_counted_twice()
    {
        await using var ledger = await LedgerAsync();
        var (rent, food) = (await ledger.CategoryAsync(isFixed: true), await ledger.CategoryAsync());
        var pay = await ledger.CategoryAsync(CategoryKind.Income);
        await ledger.StoreAsync(Limit(rent, 2000.00m), Limit(food, 300.00m),
            Amount(BudgetKind.Income, 5000.00m), Amount(BudgetKind.Bills, 1800.00m), Amount(BudgetKind.Spending, 500.00m));
        await ledger.AddAsync(-1750.00m, rent, Day(1, 2));
        await ledger.AddAsync(4000.00m, pay, Day(1, 5));
        await ledger.AddAsync(-90.00m, food, Day(1, 6));
        await ledger.AddAsync(-25.00m, null, Day(1, 7));
        // After today, so not counted yet
        await ledger.AddAsync(-70.00m, food, Day(1, 20));

        var budget = await ledger.BudgetAsync(Day(1), Day(1, 15));

        Assert.Equal(new BudgetCategory(food, 300.00m, 90.00m, 210.00m, 12.35m), Assert.Single(budget.Categories));
        Assert.Equal(new BudgetLine(5000.00m, false, 4000.00m, 1000.00m), budget.Income);
        Assert.Equal(new BudgetLine(1800.00m, false, 1750.00m, 50.00m), budget.Bills);
        Assert.Equal(new BudgetLine(200.00m, false, 25.00m, 175.00m, 10.29m), budget.EverythingElse);
        Assert.Equal(new UnbudgetedCategory(null, 25.00m), Assert.Single(budget.Unbudgeted));
        Assert.Equal((500.00m, 2700.00m), (budget.SpendingBudget, budget.LeftForSavings));
        // Bills and spending together, and what the actuals leave of the income
        Assert.Equal((new BudgetTotal(2300.00m, 1865.00m, 435.00m), 2135.00m), (budget.Total, budget.SavedSoFar));
        var months = await ledger.Api.SendOkAsync<List<BudgetMonth>>(HttpMethod.Get, "/api/budgets/months?today=2027-01-15");
        // The opening balance is dated the day before, in December
        Assert.Equal([new BudgetMonth(new DateOnly(2026, 12, 1), null, 0m), new BudgetMonth(Day(1), 2300.00m, 1865.00m)], months);
        var limits = await ledger.Api.SendOkAsync<List<LimitResponse>>(HttpMethod.Get, "/api/budgets?month=2027-01-01&today=2027-01-15");
        Assert.Contains(limits, l => l.CategoryId == rent);
    }

    [Fact]
    public async Task R68_Left_for_savings_may_be_below_zero()
    {
        await using var ledger = await LedgerAsync();
        await ledger.StoreAsync(Amount(BudgetKind.Income, 1000.00m), Amount(BudgetKind.Bills, 900.00m), Amount(BudgetKind.Spending, 300.00m));

        Assert.Equal(-200.00m, (await ledger.BudgetAsync(Day(1), Day(1, 15))).LeftForSavings);
    }

    [Fact]
    public async Task R68_An_ignored_charge_is_out_of_the_budget_but_in_the_spending_report()
    {
        await using var ledger = await LedgerAsync();
        var food = await ledger.CategoryAsync();
        await ledger.StoreAsync(Limit(food, 100.00m), Amount(BudgetKind.Spending, 150.00m));
        await ledger.AddAsync(-10.00m, food, Day(1, 5));
        foreach (var (amount, ignored) in new[] { (-20.00m, IgnoredFrom.Budget), (-40.00m, IgnoredFrom.Everything) })
        {
            var created = await ledger.AddAsync(amount, food, Day(1, 6));
            using var scope = ledger.App.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Set<Transaction>().SingleAsync(t => t.Id == created.Id)).Ignore(ignored);
            await db.SaveChangesAsync();
        }

        var budget = await ledger.BudgetAsync(Day(1), Day(1, 31));

        Assert.Equal(10.00m, Assert.Single(budget.Categories).Actual);
        Assert.Equal(10.00m, budget.FlexibleSpent);
        Assert.Equal(30.00m, (await ledger.Api.SummaryAsync(Day(1), Day(1, 31))).Spending);
    }

    [Theory]
    [InlineData(29, "33.33")]
    [InlineData(31, "100.00")]
    [InlineData(1, "3.22")]
    public async Task R69_What_is_left_is_split_over_the_days_left_rounded_down(int day, string perDay)
    {
        await using var ledger = await LedgerAsync();
        var (rent, food) = (await ledger.CategoryAsync(isFixed: true), await ledger.CategoryAsync());
        await ledger.StoreAsync(Limit(food, 100.00m), Amount(BudgetKind.Spending, 150.00m));
        await ledger.AddAsync(-1800.00m, rent, Day(1, 1));
        await ledger.AddAsync(-30.00m, food, Day(1, 1));
        await ledger.AddAsync(-20.00m, null, Day(1, 1));

        var budget = await ledger.BudgetAsync(Day(1), Day(1, day));

        // Fixed costs take nothing from it
        Assert.Equal((150.00m, 50.00m, 100.00m), (budget.SpendingBudget, budget.FlexibleSpent, budget.LeftToSpend));
        Assert.Equal(decimal.Parse(perDay, System.Globalization.CultureInfo.InvariantCulture), budget.PerDay);
    }

    [Fact]
    public async Task R69_Once_over_nothing_is_left_per_day_and_a_past_month_has_no_figure()
    {
        await using var ledger = await LedgerAsync();
        await ledger.StoreAsync(Amount(BudgetKind.Spending, 50.00m));
        await ledger.AddAsync(-62.50m, null, Day(1, 5));

        var over = await ledger.BudgetAsync(Day(1), Day(1, 15));
        var past = await ledger.BudgetAsync(Day(1), Day(2, 3));

        Assert.Equal((-12.50m, 0m), (over.LeftToSpend, over.PerDay));
        Assert.Equal((-12.50m, null), (past.LeftToSpend, past.PerDay));
    }

    private static Task<BudgetDetailResponse> DetailAsync(Ledger ledger, string part, DateOnly month, DateOnly today) =>
        ledger.Api.SendOkAsync<BudgetDetailResponse>(HttpMethod.Get, $"/api/budgets/detail?part={part}&month={month:yyyy-MM-dd}&today={today:yyyy-MM-dd}");

    [Fact]
    public async Task R75_A_budgets_own_screen_adds_up_to_its_actual()
    {
        await using var ledger = await LedgerAsync();
        var (food, rent, pay) = (await ledger.CategoryAsync(), await ledger.CategoryAsync(isFixed: true), await ledger.CategoryAsync(CategoryKind.Income));
        await ledger.StoreAsync(Limit(food, 300.00m));
        await ledger.AddAsync(-70.00m, food, new DateOnly(2026, 12, 9));
        var first = await ledger.AddAsync(-45.00m, food, Day(1, 5));
        await ledger.AddAsync(-20.00m, food, Day(1, 9));
        var back = await ledger.AddAsync(5.01m, food, Day(1, 12));
        await ledger.AddAsync(-1750.00m, rent, Day(1, 2));
        await ledger.AddAsync(4000.00m, pay, Day(1, 5));
        await ledger.AddAsync(-25.00m, null, Day(1, 7));
        // After today, so not counted yet
        await ledger.AddAsync(-500.00m, food, Day(1, 20));

        var detail = await DetailAsync(ledger, $"Category&categoryId={food}", Day(1), Day(1, 15));

        Assert.Equal((59.99m, 20.00m, 45.00m), (detail.Total, detail.Average, detail.Largest));
        Assert.Equal(Assert.Single((await ledger.BudgetAsync(Day(1), Day(1, 15))).Categories).Actual, detail.Total);
        Assert.Equal((3, back.Id, first.Id), (detail.Transactions.Count, detail.Transactions[0].TransactionId, detail.Transactions[2].TransactionId));
        Assert.Equal((12, new DateOnly(2026, 2, 1), 70.00m, 59.99m), (detail.Months.Count, detail.Months[0].Month, detail.Months[10].Amount, detail.Months[11].Amount));
        Assert.Equal(1750.00m, (await DetailAsync(ledger, "Bills", Day(1), Day(1, 15))).Total);
        Assert.Equal(4000.00m, (await DetailAsync(ledger, "Income", Day(1), Day(1, 15))).Total);
        Assert.Equal(25.00m, (await DetailAsync(ledger, "Category", Day(1), Day(1, 15))).Total);

        // An earlier month among the bars changes the list, not the bars
        var december = await DetailAsync(ledger, $"Category&categoryId={food}", new DateOnly(2026, 12, 1), Day(1, 15));
        Assert.Equal((70.00m, 1), (december.Total, december.Transactions.Count));
        Assert.Equal(detail.Months, december.Months);
        var empty = await DetailAsync(ledger, $"Category&categoryId={food}", new DateOnly(2026, 11, 1), Day(1, 15));
        Assert.Equal((0m, null, null), (empty.Total, empty.Average, empty.Largest));
    }

    [Fact]
    public async Task R75_All_spending_and_everything_else_have_a_usual_of_full_months()
    {
        await using var ledger = await LedgerAsync();
        var (food, trips, rent) = (await ledger.CategoryAsync(), await ledger.CategoryAsync(), await ledger.CategoryAsync(isFixed: true));
        await ledger.StoreAsync(Limit(food, 300.00m));
        // The opening balance is dated in December, so January to March are full
        await ledger.AddAsync(-999.00m, trips, Day(1, 5));
        await ledger.AddAsync(-100.00m, food, Day(2, 5));
        await ledger.AddAsync(-10.00m, trips, Day(2, 6));
        await ledger.AddAsync(-1800.00m, rent, Day(2, 7));
        await ledger.AddAsync(-15.01m, null, Day(3, 6));
        await ledger.AddAsync(-40.00m, trips, Day(4, 2));
        await ledger.AddAsync(-60.00m, food, Day(4, 3));

        var spending = await DetailAsync(ledger, "Spending", Day(4), Day(4, 15));
        var rest = await DetailAsync(ledger, "EverythingElse", Day(4), Day(4, 15));

        Assert.Equal((100.00m, 374.67m, 3), (spending.Total, spending.Usual, spending.UsualMonths));
        Assert.Equal((40.00m, 341.34m, 3), (rest.Total, rest.Usual, rest.UsualMonths));
        Assert.Equal([food, trips], spending.Transactions.Select(t => t.CategoryId!.Value));
        Assert.Equal((null, 0), ((await DetailAsync(ledger, "Spending", Day(1), Day(4, 15))).Usual, (await DetailAsync(ledger, "Spending", Day(1), Day(4, 15))).UsualMonths));
    }
}
