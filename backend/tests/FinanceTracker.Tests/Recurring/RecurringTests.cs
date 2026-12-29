using System.Net;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Recurring.Domain;
using FinanceTracker.Api.Modules.Recurring.Features.Items;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Recurring;

public class RecurringTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static DateOnly Day(int month, int day = 1) => new(2027, month, day);

    private static Task<RecurringResponse> ListAsync(HttpClient api, DateOnly today) =>
        api.SendOkAsync<RecurringResponse>(HttpMethod.Get, $"/api/recurring?today={today:yyyy-MM-dd}");

    private static async Task<HttpStatusCode> PostAsync(HttpClient api, string key, string action, DateOnly today) =>
        (await api.SendAsync(HttpMethod.Post, $"/api/recurring/{key}/{action}?today={today:yyyy-MM-dd}")).StatusCode;

    private static async Task ChargeAsync(HttpClient api, Guid account, Guid payee, Guid category, decimal amount, params DateOnly[] dates)
    {
        foreach (var date in dates)
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, amount, category, date) with { PayeeId = payee });
    }

    [Fact]
    public async Task R73_Card_payments_and_transfers_are_listed_once_and_left_out_of_the_bill_totals()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var checking = await api.CreateAccountAsync(LedgerApi.NewAccount("Checking"));
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount("Savings", countsAsSaving: true));
        var visa = await api.CreateAccountAsync(LedgerApi.NewAccount("Visa") with { Type = AccountType.CreditCard, Class = AccountClass.Liability });
        var rent = (await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id;
        var landlord = await api.CreatePayeeAsync();
        // A card that isn't connected: the payment is a payee's charge in the Credit card payment category
        var (cardPayment, otherCard) = ((await api.CategoryAsync("Credit card payment")).Id, await api.CreatePayeeAsync());
        foreach (var month in new[] { 1, 2, 3 })
        {
            await ChargeAsync(api, checking.Id, landlord.Id, rent, -1800.00m, Day(month, 2));
            await ChargeAsync(api, checking.Id, otherCard.Id, cardPayment, -75.00m, Day(month, 3));
            await api.CreateTransferAsync(checking.Id, visa.Id, 200.00m, Day(month, 20));
            await api.CreateTransferAsync(checking.Id, savings.Id, 500.00m, Day(month, 16));
        }
        var before = await api.SummaryAsync(Day(1), Day(3, 31));
        var balances = (await api.BalancesAsync(Day(3, 31))).Accounts.Select(a => a.Balance).ToList();

        var response = await ListAsync(api, Day(3, 30));

        Assert.Equal(
            [("Savings", RecurringType.Transfer, -500.00m), ("Visa", RecurringType.CardPayment, -200.00m)],
            response.Items.Where(i => i.PayeeId == null).OrderBy(i => i.Name).Select(i => (i.Name, i.Type, i.Amount)));
        Assert.All(response.Items.Where(i => i.PayeeId == null), i => Assert.Equal(checking.Id, i.AccountId));
        Assert.Equal(4, response.Items.Count);
        Assert.Equal(RecurringType.CardPayment, response.Items.Single(i => i.PayeeId == otherCard.Id).Type);
        Assert.Equal((1, 1800.00m), (response.NextSevenDays.Count, response.NextSevenDays.Total));
        Assert.Equal((0, 0m, 2), (response.Later.Count, response.Later.Total, response.Later.Entries.Count));
        Assert.Equal(21600.00m, response.Totals.Single(t => t.Type == RecurringType.Bill).Yearly);
        Assert.Equal(3300.00m, response.Totals.Single(t => t.Type == RecurringType.CardPayment).Yearly);

        var after = await api.SummaryAsync(Day(1), Day(3, 31));
        Assert.Equal((before.Income, before.Spending), (after.Income, after.Spending));
        Assert.Equal(balances, (await api.BalancesAsync(Day(3, 31))).Accounts.Select(a => a.Balance).ToList());
    }

    [Fact]
    public async Task R73_An_items_history_lists_every_charge_and_adds_them_up_by_month()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var checking = await api.CreateAccountAsync(LedgerApi.NewAccount("Checking"));
        var visa = await api.CreateAccountAsync(LedgerApi.NewAccount("Visa") with { Type = AccountType.CreditCard, Class = AccountClass.Liability });
        var (fixedCost, gym) = ((await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id, await api.CreatePayeeAsync());
        await ChargeAsync(api, checking.Id, gym.Id, fixedCost, -30.00m, Day(1, 10), Day(2, 10), Day(3, 10));
        // Off the schedule, and still in the history
        await ChargeAsync(api, checking.Id, gym.Id, fixedCost, -12.50m, Day(3, 20));
        foreach (var month in new[] { 1, 2, 3 })
            await api.CreateTransferAsync(checking.Id, visa.Id, 200.00m, Day(month, 15));
        var today = Day(4, 5);
        var items = (await ListAsync(api, today)).Items;
        Task<RecurringHistory> HistoryAsync(string key) =>
            api.SendOkAsync<RecurringHistory>(HttpMethod.Get, $"/api/recurring/{key}/history?today={today:yyyy-MM-dd}");

        var key = items.Single(i => i.PayeeId == gym.Id).Key;
        var history = await HistoryAsync(key);

        Assert.Equal([Day(3, 20), Day(3, 10), Day(2, 10), Day(1, 10)], history.Charges.Select(c => c.Date));
        Assert.Equal([-12.50m, -30.00m, -30.00m, -30.00m], history.Charges.Select(c => c.Amount));
        Assert.Equal((12, new DateOnly(2026, 5, 1), Day(4)), (history.Months.Count, history.Months[0].Month, history.Months[^1].Month));
        Assert.Equal([0m, 30.00m, 30.00m, 42.50m, 0m], history.Months.TakeLast(5).Select(m => m.Amount));
        Assert.Equal((102.50m, 4, true), (history.Total, history.Over, history.Estimated));
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Get, $"/api/transactions/{history.Charges[0].TransactionId}");

        await api.SendAsync(HttpMethod.Put, $"/api/recurring/{key}?today=2027-04-05", new EditRecurringRequest(null, null, null, 35.00m, null));
        Assert.False((await HistoryAsync(key)).Estimated);
        var card = await HistoryAsync(items.Single(i => i.PayeeId == null).Key);
        Assert.Equal((3, 600.00m), (card.Charges.Count, card.Total));
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync("/api/recurring/p.none/history?today=2027-04-05")).StatusCode);
    }

    [Fact]
    public async Task R73_An_items_history_lists_ignored_charges_without_adding_them()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (fixedCost, gym) = ((await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id, await api.CreatePayeeAsync());
        await ChargeAsync(api, account.Id, gym.Id, fixedCost, -30.00m, Day(1, 10), Day(2, 10), Day(3, 10));
        await ChargeAsync(api, account.Id, gym.Id, fixedCost, -12.50m, Day(3, 20), Day(3, 25));
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Set<Transaction>().SingleAsync(t => t.Date == Day(3, 20))).Ignore(IgnoredFrom.Everything);
            (await db.Set<Transaction>().SingleAsync(t => t.Date == Day(2, 10))).Ignore(IgnoredFrom.Budget);
            await db.SaveChangesAsync();
        }
        var today = Day(4, 5);
        var key = Assert.Single((await ListAsync(api, today)).Items).Key;

        var history = await api.SendOkAsync<RecurringHistory>(HttpMethod.Get, $"/api/recurring/{key}/history?today={today:yyyy-MM-dd}");

        Assert.Equal(
            [(Day(3, 25), false), (Day(3, 20), true), (Day(3, 10), false), (Day(2, 10), true), (Day(1, 10), false)],
            history.Charges.Select(c => (c.Date, c.Ignored)));
        Assert.Equal((102.50m, 42.50m), (history.Total, history.Months[^2].Amount));
    }

    [Fact]
    public async Task R70_Charges_ignored_from_everything_are_left_out()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (fixedCost, shop) = ((await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id, await api.CreatePayeeAsync());
        await ChargeAsync(api, account.Id, shop.Id, fixedCost, -9.00m, Day(1, 5), Day(2, 5), Day(3, 5));
        Assert.Single((await ListAsync(api, Day(3, 6))).Items);

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Set<Transaction>().SingleAsync(t => t.Date == Day(2, 5))).Ignore(IgnoredFrom.Everything);
            await db.SaveChangesAsync();
        }

        Assert.Empty((await ListAsync(api, Day(3, 6))).Items);
    }

    [Fact]
    public async Task R71_An_edited_amount_stays_and_an_edited_date_lasts_until_the_next_charge()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (fixedCost, gym) = ((await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id, await api.CreatePayeeAsync());
        await ChargeAsync(api, account.Id, gym.Id, fixedCost, -30.00m, Day(1, 10), Day(2, 10), Day(3, 10));
        var found = Assert.Single((await ListAsync(api, Day(3, 11))).Items);
        Assert.Equal((-30.00m, Day(4, 10)), (found.Amount, found.NextDate));
        var url = $"/api/recurring/{found.Key}?today=2027-03-11";

        await api.SendRefusedAsync(HttpMethod.Put, url, new EditRecurringRequest(null, null, null, -5m, null), "amount");
        await api.SendRefusedAsync(HttpMethod.Put, url, new EditRecurringRequest(null, null, null, null, Day(3, 10)), "nextDate");
        var edit = await api.SendAsync(HttpMethod.Put, url,
            new EditRecurringRequest(RecurringType.Transfer, null, null, 35.00m, Day(4, 20)));
        Assert.Equal(HttpStatusCode.NoContent, edit.StatusCode);
        var edited = Assert.Single((await ListAsync(api, Day(3, 11))).Items);
        Assert.Equal((-35.00m, Day(4, 20), RecurringType.Transfer), (edited.Amount, edited.NextDate, edited.Type));

        await ChargeAsync(api, account.Id, gym.Id, fixedCost, -31.00m, Day(4, 20));
        var paid = Assert.Single((await ListAsync(api, Day(4, 21))).Items);
        Assert.Equal((-35.00m, Day(4, 20), Day(5, 10)), (paid.Amount, paid.LastDate, paid.NextDate));
    }

    [Fact]
    public async Task R72_The_calendar_ticks_what_is_paid_and_shows_what_is_expected()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (fixedCost, gym) = ((await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id, await api.CreatePayeeAsync());
        await ChargeAsync(api, account.Id, gym.Id, fixedCost, -30.00m, Day(1, 10), Day(2, 10), Day(3, 10));

        var march = await api.SendOkAsync<List<CalendarEntry>>(HttpMethod.Get, "/api/recurring/calendar?month=2027-03-01&today=2027-03-11");
        var april = await api.SendOkAsync<List<CalendarEntry>>(HttpMethod.Get, "/api/recurring/calendar?month=2027-04-01&today=2027-03-11");

        Assert.Equal([(Day(3, 10), true)], march.Select(e => (e.Date, e.Paid)));
        Assert.Equal([(Day(4, 10), false)], april.Select(e => (e.Date, e.Paid)));
        Assert.True(Assert.Single((await ListAsync(api, Day(5, 11))).Items).Inactive);
    }

    [Fact]
    public async Task R72_An_inactive_item_marked_active_is_expected_on_its_next_usual_day()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (fixedCost, gym) = ((await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id, await api.CreatePayeeAsync());
        await ChargeAsync(api, account.Id, gym.Id, fixedCost, -30.00m, Day(1, 10), Day(2, 10), Day(3, 10));
        var today = Day(5, 20);
        var inactive = await ListAsync(api, today);
        var item = Assert.Single(inactive.Items);
        Assert.Equal((true, 0, 0m), (item.Inactive, inactive.Later.Count, inactive.Totals.Sum(t => t.Yearly)));

        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(api, item.Key, "activate", today));

        var active = await ListAsync(api, today);
        Assert.Equal((false, Day(6, 10), -30.00m), (active.Items[0].Inactive, active.Items[0].NextDate, active.Items[0].Amount));
        Assert.Equal((1, 360.00m), (active.Later.Count, active.Totals.Sum(t => t.Yearly)));
        // An active item keeps its date, and no payment for another whole period makes this one inactive again
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(api, item.Key, "activate", Day(6, 20)));
        Assert.Equal(Day(6, 10), (await ListAsync(api, Day(6, 20))).Items[0].NextDate);
        Assert.True((await ListAsync(api, Day(7, 11))).Items[0].Inactive);
        Assert.Equal(HttpStatusCode.NotFound, await PostAsync(api, "nothing", "activate", today));
    }

    [Fact]
    public async Task R70_Hidden_stays_hidden_through_a_payee_merge_until_restored()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var fixedCost = (await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true))).Id;
        var (old, kept) = (await api.CreatePayeeAsync(), await api.CreatePayeeAsync());
        await ChargeAsync(api, account.Id, old.Id, fixedCost, -30.00m, Day(1, 10), Day(2, 10), Day(3, 10));
        var key = Assert.Single((await ListAsync(api, Day(3, 11))).Items).Key;
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(api, key, "hide", Day(3, 11)));

        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{old.Id}/merge", new MergePayeeRequest(kept.Id));

        var merged = await ListAsync(api, Day(3, 11));
        Assert.Empty(merged.Items);
        var hidden = Assert.Single(merged.Hidden);
        Assert.Equal(kept.Name, hidden.Name);
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(api, hidden.Key, "restore", Day(3, 11)));
        var restored = await ListAsync(api, Day(3, 11));
        Assert.Equal(kept.Id, Assert.Single(restored.Items).PayeeId);
        Assert.Empty(restored.Hidden);
    }

    [Fact]
    public async Task R73_A_merged_category_is_followed_by_an_edited_item()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var payee = await api.CreatePayeeAsync();
        var (own, old, into) = ((await api.CreateCategoryAsync()).Id, (await api.CreateCategoryAsync()).Id, (await api.CreateCategoryAsync()).Id);
        await ChargeAsync(api, account.Id, payee.Id, own, -10.00m, Day(1, 10), Day(2, 10), Day(3, 10));
        var key = Assert.Single((await ListAsync(api, Day(3, 11))).Items).Key;
        (await api.SendAsync(HttpMethod.Put, $"/api/recurring/{key}?today=2027-03-11", new { categoryId = old })).EnsureSuccessStatusCode();
        Assert.Equal(old, Assert.Single((await ListAsync(api, Day(3, 11))).Items).CategoryId);

        await api.SendOkAsync<object>(HttpMethod.Post, $"/api/categories/{old}/merge", new { intoId = into });

        Assert.Equal(into, Assert.Single((await ListAsync(api, Day(3, 11))).Items).CategoryId);
    }
}
