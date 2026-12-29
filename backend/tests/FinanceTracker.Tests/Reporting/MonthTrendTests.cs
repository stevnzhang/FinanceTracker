using System.Net;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Reporting.Domain;
using FinanceTracker.Api.Modules.Reporting.Features.MonthTrend;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Reporting;

public class UsualTests
{
    private static DateOnly Day(int year, int month, int day = 1) => new(year, month, day);

    [Fact]
    public void R29_Usual_uses_the_six_months_before()
    {
        Assert.Equal(
            [Day(2027, 1), Day(2026, 12), Day(2026, 11), Day(2026, 10), Day(2026, 9), Day(2026, 8)],
            Usual.MonthsBefore(Day(2027, 2), ledgerStart: Day(2025, 1)));
    }

    [Fact]
    public void R29_A_month_the_ledger_starts_partway_through_does_not_count()
    {
        Assert.Equal([Day(2026, 12), Day(2026, 11)], Usual.MonthsBefore(Day(2027, 1), ledgerStart: Day(2026, 10, 12)));
        Assert.Equal([Day(2026, 12), Day(2026, 11), Day(2026, 10)], Usual.MonthsBefore(Day(2027, 1), ledgerStart: Day(2026, 10, 1)));
        Assert.Empty(Usual.MonthsBefore(Day(2026, 11), ledgerStart: Day(2026, 10, 12)));
    }

    [Fact]
    public void R29_No_history_means_no_comparison()
    {
        Assert.Null(Usual.Average([]));
        Assert.Null(Usual.Change(50.00m, null));
    }

    [Fact]
    public void R29_The_percent_is_hidden_when_usual_is_zero_or_less()
    {
        Assert.Equal(0.25m, Usual.Change(125.00m, 100.00m));
        Assert.Equal(-1m, Usual.Change(0m, 100.00m));
        Assert.Null(Usual.Change(50.00m, 0m));
        Assert.Null(Usual.Change(50.00m, -10.00m));
    }
}

/// <summary>Each test has a database of its own, since usual depends on when the whole ledger starts</summary>
public class MonthTrendTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static DateOnly Day(int month, int day = 1) => new(2027, month, day);

    [Fact]
    public async Task R29_The_current_month_is_compared_up_to_the_same_day()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (rent, food, travel) = ((await api.CategoryAsync("Rent")).Id, (await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Travel")).Id);
        async Task Spend(Guid category, DateOnly day, decimal amount) =>
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -amount, category, day));

        // January is older than the six months before August, so its large amount must not count
        await Spend(food, Day(1, 5), 9000.00m);
        for (var month = 2; month <= 7; month++)
        {
            await Spend(rent, Day(month, 25), 1800.00m);
            await Spend(food, Day(month, 5), 100.00m);
            await Spend(food, Day(month, 25), 50.00m);
        }
        await Spend(travel, Day(3, 6), 60.00m);
        await Spend(rent, Day(8, 1), 1800.00m);
        await Spend(food, Day(8, 10), 88.00m);
        await Spend(travel, Day(8, 10), 50.00m);
        await Spend(food, Day(8, 30), 500.00m);

        var months = await api.TrendAsync(Day(8), today: Day(8, 20));

        Assert.Equal([Day(3), Day(4), Day(5), Day(6), Day(7), Day(8)], months.Select(m => m.Month));
        var august = months[^1];
        Assert.True(august.IsCurrent);
        Assert.Equal(138.00m, august.Flexible);
        Assert.Equal(160.00m, august.UsualMonth);
        Assert.Equal(110.00m, august.UsualByToday);
        Assert.Equal(0.2545m, decimal.Round(august.Change!.Value, 4));

        // Travel was bought in one month of the six, so the other five count as zero
        Assert.Equal(new TrendCategory(food, 88.00m, 100.00m, -12.00m), august.Categories.Single(c => c.CategoryId == food));
        Assert.Equal(new TrendCategory(travel, 50.00m, 10.00m, 40.00m), august.Categories.Single(c => c.CategoryId == travel));
        Assert.Equal(1800.00m, august.Categories.Single(c => c.CategoryId == rent).Usual);

        // Rent usually paid on the 25th still compares with a whole month's rent
        var early = (await api.TrendAsync(Day(8), today: Day(8, 1)))[^1];
        Assert.Equal((1800.00m, 0m), (early.Categories.Single(c => c.CategoryId == rent).Usual, early.UsualByToday));

        var july = months[^2];
        Assert.False(july.IsCurrent);
        Assert.Null(july.UsualByToday);
        Assert.Equal((150.00m, 160.00m, -0.0625m), (july.Flexible, july.UsualMonth, july.Change));
    }

    [Fact]
    public async Task R29_Every_month_shown_together_has_the_usual_of_the_newest()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var misc = (await api.CategoryAsync("Misc")).Id;
        for (var month = 1; month <= 6; month++)
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -100.00m * month, misc, Day(month, 10)));

        // January to June are the six before the last six; June's usual is January to May, 300 on average
        var months = await api.TrendAsync(Day(2), today: Day(12, 20));

        Assert.Equal(Day(6), months[^1].Month);
        Assert.All(months, m => Assert.Equal(300.00m, m.UsualMonth));
        Assert.Equal(-1m / 3, months[1].Change!.Value, 4);
        Assert.Equal(new TrendCategory(misc, 200.00m, 300.00m, -100.00m), Assert.Single(months[1].Categories));
    }

    [Fact]
    public async Task R29_The_31st_is_compared_with_whole_shorter_months()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var misc = (await api.CategoryAsync("Misc")).Id;
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -20.00m, misc, Day(1, 31)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -40.00m, misc, Day(2, 28)));

        var march = (await api.TrendAsync(Day(3), today: Day(3, 31)))[^1];
        Assert.Equal(30.00m, march.UsualByToday);

        march = (await api.TrendAsync(Day(3), today: Day(3, 28)))[^1];
        Assert.Equal(20.00m, march.UsualByToday);
    }

    [Fact]
    public async Task R29_The_first_months_have_little_or_no_usual()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;

        var empty = Assert.Single(await api.TrendAsync(Day(3), today: Day(3, 15)));
        Assert.Equal((0m, null, null), (empty.Flexible, empty.UsualMonth, empty.Change));

        Assert.Null((await api.TrendResponseAsync(Day(3), today: Day(3, 15))).LatestMonth);

        // The account opens on Dec 31, so December is only partly there and January is the first complete month
        var account = await api.CreateAccountAsync();
        var misc = (await api.CategoryAsync("Misc")).Id;
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m, misc, Day(1, 10)));

        var months = await api.TrendAsync(Day(2), today: Day(2, 15));

        Assert.Equal([new DateOnly(2026, 12, 1), Day(1), Day(2)], months.Select(m => m.Month));
        Assert.Equal([10.00m, 10.00m, 10.00m], months.Select(m => m.UsualMonth));
        Assert.Equal(-1m, months[^1].Change);

        // A month later than today, or holding only an opening balance, is never the latest with activity
        Assert.Equal(Day(1), (await api.TrendResponseAsync(Day(2), today: Day(2, 15))).LatestMonth);
        Assert.Null((await api.TrendResponseAsync(new DateOnly(2026, 12, 1), today: new DateOnly(2026, 12, 31))).LatestMonth);
    }

    [Fact]
    public async Task R32_Trend_leaves_out_waiting_imports_and_counts_saved_and_older_months()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var checking = await api.CreateAccountAsync();
        var misc = (await api.CategoryAsync("Misc")).Id;
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(countsAsSaving: true));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -12.00m, misc, Day(1, 10)));
        await api.CreateTransferAsync(checking.Id, savings.Id, 500.00m, Day(1, 16));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await new LedgerImports(db).AddWaitingAsync(checking.Id, [new ImportedLine(Guid.NewGuid(), Day(1, 11), -30.00m)], default);
            await db.SaveChangesAsync();
        }

        // March to August are the last six months, so January is in the six before those, whichever of them is chosen
        var months = await api.TrendAsync(Day(1), today: Day(8, 20));

        Assert.Equal([new DateOnly(2026, 12, 1), Day(1), Day(2)], months.Select(m => m.Month));
        Assert.Equal(months.Select(m => m.Month), (await api.TrendAsync(Day(2), today: Day(8, 20))).Select(m => m.Month));
        Assert.Equal(Day(3), (await api.TrendAsync(Day(3), today: Day(8, 20)))[0].Month);
        Assert.Equal((12.00m, 500.00m, false), (months[1].Flexible, months[1].Saved, months[1].IsCurrent));
        Assert.Equal([misc], months[1].Categories.Select(c => c.CategoryId!.Value));
    }

    [Fact]
    public async Task A_trend_cannot_be_asked_for_a_month_after_today()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var response = await api.SendAsync(HttpMethod.Get, "/api/reports/trend?month=2027-02-01&today=2027-01-28");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
