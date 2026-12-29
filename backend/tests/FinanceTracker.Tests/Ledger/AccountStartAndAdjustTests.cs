using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Ledger;

public class AccountStartAndAdjustTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

    private static CreateAccountRequest Account(decimal opening, DateOnly start, bool liability = false) =>
        LedgerApi.NewAccount(openingBalance: opening) with
        {
            OpeningDate = start,
            Type = liability ? AccountType.CreditCard : AccountType.Checking,
            Class = liability ? AccountClass.Liability : AccountClass.Asset,
        };

    private async Task WaitingAsync(Guid accountId, DateOnly date, decimal amount)
    {
        await using var db = fixture.CreateDb();
        await new LedgerImports(db).AddWaitingAsync(accountId, [new ImportedLine(Guid.NewGuid(), date, amount)], default);
        await db.SaveChangesAsync();
    }

    private async Task<decimal> BalanceAsync(Guid accountId, DateOnly? asOf = null)
    {
        await using var db = fixture.CreateDb();
        return await db.Set<Transaction>().Where(t => t.AccountId == accountId && !t.IsWaiting && (asOf == null || t.Date <= asOf)).SumAsync(t => t.Amount);
    }

    private static Task<AccountResponse> StartBeforeHistoryAsync(HttpClient api, Guid id) =>
        api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{id}/start-before-history");

    private static Task<AdjustmentResponse> AdjustAsync(HttpClient api, Guid id, decimal balance) =>
        api.SendOkAsync<AdjustmentResponse>(HttpMethod.Post, $"/api/accounts/{id}/adjust", new AdjustBalanceRequest(Guid.NewGuid(), balance));

    [Fact]
    public async Task R43_The_oldest_transaction_date_counts_only_confirmed_ones()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(5520.00m, new DateOnly(2027, 1, 29)));
        Assert.Null(checking.OldestTransactionDate);

        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, 1000.00m, date: new DateOnly(2027, 1, 2)));
        await WaitingAsync(checking.Id, new DateOnly(2026, 12, 1), -999.00m);
        var deleted = await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -77.00m, date: new DateOnly(2026, 12, 15)));
        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{deleted.Id}");

        var listed = (await api.GetFromJsonAsync<List<AccountResponse>>("/api/accounts", LedgerApi.Json))!.Single(a => a.Id == checking.Id);
        Assert.Equal(new DateOnly(2027, 1, 2), listed.OldestTransactionDate);
        var one = await api.SendOkAsync<AccountResponse>(HttpMethod.Get, $"/api/accounts/{checking.Id}");
        Assert.Equal(new DateOnly(2027, 1, 2), one.OldestTransactionDate);
    }

    [Fact]
    public async Task R43_E11_Starting_before_your_history_keeps_the_balance_entered()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(5520.00m, new DateOnly(2027, 1, 29)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, 1000.00m, date: new DateOnly(2027, 1, 2)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, 320.00m, date: new DateOnly(2027, 1, 20)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -50.00m, date: new DateOnly(2027, 1, 30)));
        await WaitingAsync(checking.Id, new DateOnly(2026, 12, 1), -999.00m);

        var started = await StartBeforeHistoryAsync(api, checking.Id);

        Assert.Equal((4200.00m, new DateOnly(2027, 1, 1)), (started.OpeningBalance!.Value, started.OpeningDate!.Value));
        Assert.Equal(5520.00m - 50.00m, await BalanceAsync(checking.Id));
        var opening = (await api.TransactionsAsync(checking.Id)).Single(t => t.Date == new DateOnly(2027, 1, 1));
        await using var db = fixture.CreateDb();
        var log = await db.ChangeLog.Where(e => e.EntityId == opening.Id && e.OldValue != null).ToListAsync();
        Assert.Contains(log, e => e.Field == "Amount");
        Assert.Contains(log, e => e.Field == "Date");
    }

    [Fact]
    public async Task R43_On_a_card_the_amount_owed_drops_by_what_was_charged_before_the_start()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var visa = await api.CreateAccountAsync(Account(-300.00m, new DateOnly(2027, 1, 29), liability: true));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(visa.Id, -80.00m, date: new DateOnly(2027, 1, 10)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(visa.Id, 30.00m, date: new DateOnly(2027, 1, 15)));

        var started = await StartBeforeHistoryAsync(api, visa.Id);

        Assert.Equal((-250.00m, new DateOnly(2027, 1, 9)), (started.OpeningBalance!.Value, started.OpeningDate!.Value));
        Assert.Equal(-300.00m, await BalanceAsync(visa.Id));
    }

    [Fact]
    public async Task R43_Tapping_again_after_older_history_is_confirmed_repeats_it_and_then_is_refused()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(5520.00m, new DateOnly(2027, 1, 29)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, 1320.00m, date: new DateOnly(2027, 1, 2)));
        await StartBeforeHistoryAsync(api, checking.Id);
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -100.00m, date: new DateOnly(2026, 12, 20)));

        var again = await StartBeforeHistoryAsync(api, checking.Id);

        Assert.Equal((4300.00m, new DateOnly(2026, 12, 19)), (again.OpeningBalance!.Value, again.OpeningDate!.Value));
        Assert.Equal(5520.00m, await BalanceAsync(checking.Id));
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{checking.Id}/start-before-history", new { }, "id");
    }

    [Fact]
    public async Task R43_Is_refused_without_older_history_or_for_balance_tracked_or_archived_accounts()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var noHistory = await api.CreateAccountAsync(Account(100.00m, new DateOnly(2027, 1, 29)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(noHistory.Id, -5.00m, date: new DateOnly(2027, 1, 30)));
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(trackedBy: TrackedBy.Balance));
        var archived = await api.CreateAccountAsync(Account(0m, new DateOnly(2027, 1, 29)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(archived.Id, 10.00m, date: new DateOnly(2027, 1, 2)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(archived.Id, -10.00m, date: new DateOnly(2027, 1, 3)));
        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{archived.Id}/archive");

        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{noHistory.Id}/start-before-history", new { }, "id");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{savings.Id}/start-before-history", new { }, "id");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{archived.Id}/start-before-history", new { }, "accountId");
    }

    [Fact]
    public async Task R21_An_adjustment_closes_the_gap_to_the_balance_as_of_today()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(5520.00m, Today.AddDays(-30)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -20.00m, date: Today.AddDays(-2)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(checking.Id, -500.00m, date: Today.AddDays(3)));
        await WaitingAsync(checking.Id, Today.AddDays(-1), -999.00m);

        var adjustment = await AdjustAsync(api, checking.Id, 5487.60m);

        Assert.Equal(-12.40m, adjustment.Amount);
        var created = (await api.TransactionsAsync(checking.Id)).Single(t => t.Id == adjustment.Id);
        var role = (await api.CategoriesAsync()).Single(c => c.Id == Assert.Single(created.Lines).CategoryId).Role;
        Assert.Equal((Today, -12.40m, CategoryRole.BalanceAdjustment), (created.Date, created.Amount, role));
        Assert.Equal(5487.60m, await BalanceAsync(checking.Id, Today));
    }

    [Fact]
    public async Task R21_On_a_card_the_typed_balance_is_signed_as_stored()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var visa = await api.CreateAccountAsync(Account(-300.00m, Today.AddDays(-30), liability: true));

        var adjustment = await AdjustAsync(api, visa.Id, -312.40m);

        Assert.Equal(-12.40m, adjustment.Amount);
        Assert.Equal(-312.40m, await BalanceAsync(visa.Id));
    }

    [Fact]
    public async Task R21_No_difference_balance_tracked_or_archived_accounts_are_refused()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(100.00m, Today.AddDays(-30)));
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(trackedBy: TrackedBy.Balance));
        var archived = await api.CreateAccountAsync(Account(0m, Today.AddDays(-30)));
        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{archived.Id}/archive");

        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{checking.Id}/adjust", new AdjustBalanceRequest(Guid.NewGuid(), 100.00m), "balance");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{savings.Id}/adjust", new AdjustBalanceRequest(Guid.NewGuid(), 5.00m), "accountId");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{archived.Id}/adjust", new AdjustBalanceRequest(Guid.NewGuid(), 5.00m), "accountId");
    }

    [Fact]
    public async Task R21_Sending_the_same_adjustment_again_adds_it_once()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(100.00m, Today.AddDays(-30)));
        var request = new AdjustBalanceRequest(Guid.NewGuid(), 90.00m);

        await api.SendOkAsync<AdjustmentResponse>(HttpMethod.Post, $"/api/accounts/{checking.Id}/adjust", request);
        var retried = await api.SendOkAsync<AdjustmentResponse>(HttpMethod.Post, $"/api/accounts/{checking.Id}/adjust", request);

        Assert.Equal((request.Id, -10.00m), (retried.Id, retried.Amount));
        Assert.Equal(90.00m, await BalanceAsync(checking.Id));
    }

    [Fact]
    public async Task R21_An_adjustment_can_be_deleted_and_restored_but_keeps_its_date()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync(Account(100.00m, Today.AddDays(-30)));
        var adjustment = await AdjustAsync(api, checking.Id, 90.00m);

        await api.SendRefusedAsync(HttpMethod.Post, $"/api/transactions/{adjustment.Id}/move",
            new { date = Today.AddDays(-1) }, "id");
        var deleted = await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{adjustment.Id}");
        Assert.True(deleted.IsSuccessStatusCode);
        Assert.Equal(100.00m, await BalanceAsync(checking.Id));
        await api.SendOkAsync<object>(HttpMethod.Post, $"/api/transactions/{adjustment.Id}/restore");
        Assert.Equal(90.00m, await BalanceAsync(checking.Id));
    }
}
