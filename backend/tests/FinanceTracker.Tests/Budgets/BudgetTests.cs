using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Budgets;

public class BudgetTests(ApiFixture fixture) : IClassFixture<ApiFixture>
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

    private async Task<HttpClient> SignInAsync() => await fixture.CreateSignedInBrowserAsync();

    private static async Task<LimitResponse?> LimitAsync(HttpClient api, Guid categoryId, DateOnly month, DateOnly today) =>
        (await api.GetFromJsonAsync<List<LimitResponse>>($"/api/budgets?month={month:yyyy-MM-dd}&today={today:yyyy-MM-dd}", LedgerApi.Json))!
            .SingleOrDefault(l => l.CategoryId == categoryId);

    private static Task<LimitChange> SetAsync(HttpClient api, Guid categoryId, decimal? amount) =>
        api.SendOkAsync<LimitChange>(HttpMethod.Put, $"/api/budgets/{categoryId}", new SetLimitRequest(amount));

    /// <summary>Puts a limit into a month other than the current one, which the API can't</summary>
    private async Task StoreAsync(Guid categoryId, DateOnly month, decimal? amount)
    {
        await using var db = fixture.CreateDb();
        db.Add(new CategoryLimit { Id = Guid.NewGuid(), CategoryId = categoryId, Month = month, Amount = amount });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task R45_A_limit_lasts_until_changed_and_the_past_keeps_its_own()
    {
        using var api = await SignInAsync();
        var account = await api.CreateAccountAsync();
        var food = (await api.CreateCategoryAsync()).Id;
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -212.50m, food, Day(1, 10)));
        await StoreAsync(food, Day(1), 200.00m);
        var today = Day(6, 15);

        var january = (await LimitAsync(api, food, Day(1), today))!;
        Assert.Equal((200.00m, 212.50m, -12.50m), (january.Limit, january.Spent, january.Left));
        var february = (await LimitAsync(api, food, Day(2), today))!;
        Assert.Equal((200.00m, 0m, 200.00m), (february.Limit, february.Spent, february.Left));

        await StoreAsync(food, Day(3), 250.00m);
        await StoreAsync(food, Day(5), null);

        Assert.Equal(200.00m, (await LimitAsync(api, food, Day(2), today))!.Limit);
        Assert.Equal(250.00m, (await LimitAsync(api, food, Day(4), today))!.Limit);
        Assert.Null(await LimitAsync(api, food, Day(5), today));
        Assert.Null(await LimitAsync(api, food, new DateOnly(2026, 12, 1), today));
    }

    [Fact]
    public async Task R45_Spent_is_net_spending_up_to_today_without_transfers()
    {
        using var api = await SignInAsync();
        var account = await api.CreateAccountAsync();
        var other = await api.CreateAccountAsync();
        var food = (await api.CreateCategoryAsync()).Id;
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -90.00m, food, Day(1, 5)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, 100.00m, food, Day(1, 6)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -40.00m, food, Day(1, 20)));
        await api.CreateTransferAsync(account.Id, other.Id, 500.00m, Day(1, 7));
        await StoreAsync(food, Day(1), 50.00m);

        var soFar = (await LimitAsync(api, food, Day(1), Day(1, 15)))!;

        // Money back leaves more than the limit
        Assert.Equal((-10.00m, 60.00m), (soFar.Spent, soFar.Left));
        Assert.Equal(30.00m, (await LimitAsync(api, food, Day(1), Day(2)))!.Spent);
    }

    [Fact]
    public async Task R45_A_change_takes_effect_from_the_current_month_and_can_be_undone()
    {
        using var api = await SignInAsync();
        var food = (await api.CreateCategoryAsync()).Id;
        await StoreAsync(food, ThisMonth.AddMonths(-2), 200.00m);

        var first = await SetAsync(api, food, 250.00m);
        var second = await SetAsync(api, food, 300.00m);

        Assert.Equal((false, 200.00m), (first.HadRow, first.Previous));
        Assert.Equal((true, 250.00m), (second.HadRow, second.Previous));
        Assert.Equal(300.00m, (await LimitAsync(api, food, ThisMonth, ThisMonth))!.Limit);
        Assert.Equal(200.00m, (await LimitAsync(api, food, ThisMonth.AddMonths(-1), ThisMonth))!.Limit);
        await using (var db = fixture.CreateDb())
            Assert.Equal(1, await db.Set<CategoryLimit>().CountAsync(l => l.CategoryId == food && l.Month == ThisMonth));

        await SetAsync(api, food, null);
        Assert.Null(await LimitAsync(api, food, ThisMonth, ThisMonth));

        // Undoing the month's first change brings back what was carried over
        Assert.True((await api.SendAsync(HttpMethod.Delete, $"/api/budgets/{food}")).IsSuccessStatusCode);
        Assert.Equal(200.00m, (await LimitAsync(api, food, ThisMonth, ThisMonth))!.Limit);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.005")]
    [InlineData("1000000000000")]
    public async Task R45_A_limit_is_whole_cents_above_zero(string amount)
    {
        using var api = await SignInAsync();
        var food = (await api.CreateCategoryAsync()).Id;

        await api.SendRefusedAsync(HttpMethod.Put, $"/api/budgets/{food}",
            new SetLimitRequest(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)), "amount");
    }

    [Fact]
    public async Task R45_Only_an_active_spending_category_can_have_a_limit()
    {
        using var api = await SignInAsync();
        var income = (await api.CreateCategoryAsync(LedgerApi.NewCategory(kind: Api.Modules.Ledger.Domain.CategoryKind.Income))).Id;
        var archived = (await api.CreateCategoryAsync()).Id;
        await api.SendOkAsync<object>(HttpMethod.Post, $"/api/categories/{archived}/archive");

        foreach (var id in new[] { income, archived, Guid.NewGuid() })
            await api.SendRefusedAsync(HttpMethod.Put, $"/api/budgets/{id}", new SetLimitRequest(10.00m), "categoryId");
    }

    [Fact]
    public async Task R45_A_merged_category_loses_its_limit_and_the_survivor_keeps_its_own()
    {
        using var api = await SignInAsync();
        var account = await api.CreateAccountAsync();
        var (coffee, food) = ((await api.CreateCategoryAsync()).Id, (await api.CreateCategoryAsync()).Id);
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -30.00m, coffee, Day(1, 5)));
        await StoreAsync(coffee, Day(1), 40.00m);
        await StoreAsync(food, Day(1), 100.00m);

        await api.SendOkAsync<object>(HttpMethod.Post, $"/api/categories/{coffee}/merge", new { intoId = food });

        Assert.Null(await LimitAsync(api, coffee, Day(1), Day(2)));
        var survivor = (await LimitAsync(api, food, Day(1), Day(2)))!;
        Assert.Equal((100.00m, 30.00m), (survivor.Limit, survivor.Spent));
    }

    [Fact]
    public async Task R45_An_archived_categorys_limit_shows_only_in_months_with_spending()
    {
        using var api = await SignInAsync();
        var account = await api.CreateAccountAsync();
        var food = (await api.CreateCategoryAsync()).Id;
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -30.00m, food, Day(1, 5)));
        await StoreAsync(food, Day(1), 100.00m);

        await api.SendOkAsync<object>(HttpMethod.Post, $"/api/categories/{food}/archive");

        Assert.Equal(30.00m, (await LimitAsync(api, food, Day(1), Day(3)))!.Spent);
        Assert.Null(await LimitAsync(api, food, Day(2), Day(3)));
    }
}
