using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FinanceTracker.Tests.Reporting;

public class IgnoredTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static DateOnly Day(int month, int day = 1) => new(2027, month, day);

    [Fact]
    public async Task R60_An_ignored_charge_leaves_budgets_or_every_total_but_never_the_balance()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (food, pay) = ((await api.CategoryAsync("Groceries")).Id, (await api.CreateCategoryAsync(LedgerApi.NewCategory(kind: CategoryKind.Income))).Id);
        var opening = (await api.BalancesAsync(Day(1, 1))).Accounts.SingleOrDefault(a => a.AccountId == account.Id)?.Balance ?? 0m;
        async Task Add(decimal amount, Guid category, DateOnly day, IgnoredFrom ignored)
        {
            var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, category, day));
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Set<Transaction>().SingleAsync(t => t.Id == created.Id)).Ignore(ignored);
            await db.SaveChangesAsync();
        }
        await Add(-10.00m, food, Day(1, 5), IgnoredFrom.None);
        await Add(-20.00m, food, Day(1, 6), IgnoredFrom.Budget);
        await Add(-40.00m, food, Day(1, 7), IgnoredFrom.Everything);
        await Add(100.00m, pay, Day(1, 8), IgnoredFrom.None);
        await Add(500.00m, pay, Day(1, 9), IgnoredFrom.Everything);
        // February holds nothing else, so it isn't the latest month with spending
        await Add(-80.00m, food, Day(2, 3), IgnoredFrom.Everything);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Add(new CategoryLimit { Id = Guid.NewGuid(), CategoryId = food, Month = Day(1), Amount = 50.00m });
            await db.SaveChangesAsync();
        }

        var limit = Assert.Single(await api.SendOkAsync<List<LimitResponse>>(HttpMethod.Get, "/api/budgets?month=2027-01-01&today=2027-01-31"));
        Assert.Equal((10.00m, 40.00m), (limit.Spent, limit.Left));

        var summary = await api.SummaryAsync(Day(1), Day(1, 31));
        Assert.Equal((100.00m, 30.00m, 70.00m), (summary.Income, summary.Spending, summary.LeftOver));
        Assert.Equal(30.00m, Assert.Single(summary.SpendingByCategory).Amount);
        Assert.Equal(100.00m, Assert.Single(summary.IncomeByCategory).Amount);

        var trend = await api.TrendResponseAsync(Day(2), today: Day(2, 20));
        Assert.Equal(Day(1), trend.LatestMonth);
        Assert.Equal(30.00m, trend.Months.Single(m => m.Month == Day(1)).Flexible);
        Assert.Equal(0m, trend.Months.Single(m => m.Month == Day(2)).Flexible);

        // Still listed and counted, but in neither Spent nor Income
        var totals = await api.SendOkAsync<TransactionTotals>(HttpMethod.Get, "/api/transactions/search/totals?from=2027-01-02&to=2027-01-31");
        Assert.Equal(new TransactionTotals(5, 30.00m, 100.00m), totals);

        Assert.Equal(opening + 530.00m, (await api.BalancesAsync(Day(1, 31))).Accounts.Single(a => a.AccountId == account.Id).Balance);
    }

    [Fact]
    public async Task R60_A_transfer_cannot_be_ignored()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (from, to) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        await api.CreateTransferAsync(from.Id, to.Id, 25.00m, Day(1, 5));
        await using var db = fixture.CreateDb();
        var side = await db.Set<Transaction>().SingleAsync(t => t.AccountId == from.Id && t.TransferGroupId != null);

        Assert.Equal("ignored", Assert.Throws<LedgerRuleException>(() => side.Ignore(IgnoredFrom.Budget)).Field);

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync($"""UPDATE "Transactions" SET "Ignored" = 'Budget' WHERE "Id" = {side.Id}"""));
        Assert.Equal("CK_Transactions_TransferNotIgnored", error.ConstraintName);
    }

    [Fact]
    public async Task R60_An_ignored_charge_that_becomes_a_transfer_is_no_longer_ignored()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (own, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        await using var db = fixture.CreateDb();
        var accounts = await db.Set<Account>().Where(a => a.Id == own.Id || a.Id == other.Id).ToDictionaryAsync(a => a.Id);
        var transfer = await db.Set<Category>().SingleAsync(c => c.Role == CategoryRole.Transfer);
        var charge = Transaction.CreateImported(Guid.NewGuid(), accounts[own.Id], Day(1, 5), -25.00m, 1);
        charge.Ignore(IgnoredFrom.Everything);

        charge.ConfirmAsTransfer(accounts[own.Id], accounts[other.Id], Guid.NewGuid(), transfer);

        Assert.Equal(IgnoredFrom.None, charge.Ignored);
    }
}
