using System.Net;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Reporting;

/// <summary>Each test reports on a year no other test writes to, since tests share one database</summary>
public class ReportTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R32_An_import_waiting_in_the_Inbox_counts_in_no_total()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2031, 5, 1);
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -12.00m, date: day));

        await using (var db = fixture.CreateDb())
        {
            await new LedgerImports(db).AddWaitingAsync(account.Id, [new ImportedLine(Guid.NewGuid(), day, -30.00m)], default);
            await db.SaveChangesAsync();
        }

        var summary = await api.SummaryAsync(day, day);
        Assert.Equal((12.00m, 12.00m), (summary.Spending, summary.FlexibleSpending));
        Assert.DoesNotContain(summary.SpendingByCategory, c => c.CategoryId is null);
        Assert.Equal(-12.00m, (await api.BalancesAsync(day)).Accounts.Single(a => a.AccountId == account.Id).Balance);
        Assert.Single(await api.TransactionsAsync(account.Id), t => t.Date == day);
    }

    [Fact]
    public async Task R34_Saved_is_money_moved_into_saving_accounts_minus_money_moved_back_out()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true));
        var retirement = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("401k"), countsAsSaving: true, TrackedBy.Balance));
        var (from, to) = (new DateOnly(2032, 1, 1), new DateOnly(2032, 1, 31));

        await api.CreateTransferAsync(checking.Id, savings.Id, 500.00m, new DateOnly(2032, 1, 5));
        await api.CreateTransferAsync(checking.Id, retirement.Id, 300.00m, new DateOnly(2032, 1, 6));
        await api.CreateTransferAsync(savings.Id, checking.Id, 100.00m, new DateOnly(2032, 1, 7));
        await api.CreateTransferAsync(savings.Id, retirement.Id, 50.00m, new DateOnly(2032, 1, 8));

        var summary = await api.SummaryAsync(from, to);
        Assert.Equal(700.00m, summary.Saved);
        Assert.Equal((0m, 0m), (summary.Income, summary.Spending));
    }

    [Fact]
    public async Task R10_The_savings_rate_is_empty_without_income()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var day = new DateOnly(2033, 2, 1);

        var summary = await api.SummaryAsync(day, day);

        Assert.Null(summary.SavingsRate);
    }

    [Fact]
    public async Task R06_A_refund_reduces_its_category_and_is_never_income()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var card = await api.CreateAccountAsync();
        var shopping = await api.CategoryAsync("Shopping");
        var day = new DateOnly(2034, 3, 1);

        await api.CreateTransactionAsync(LedgerApi.NewTransaction(card.Id, -80.00m, shopping.Id, day));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(card.Id, 30.00m, shopping.Id, day));

        var summary = await api.SummaryAsync(day, day);
        Assert.Equal((0m, 50.00m), (summary.Income, summary.Spending));
        Assert.Equal([(shopping.Id, 50.00m)], summary.SpendingByCategory.Select(c => (c.CategoryId!.Value, c.Amount)));
    }

    [Fact]
    public async Task Deleted_transactions_are_not_counted()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2035, 4, 1);
        var transaction = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -9.00m, date: day));

        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{transaction.Id}");

        Assert.Equal(0m, (await api.SummaryAsync(day, day)).Spending);
    }

    [Fact]
    public async Task A_summary_needs_the_end_date_on_or_after_the_start()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var response = await api.SendAsync(HttpMethod.Get, "/api/reports/summary?from=2031-02-01&to=2031-01-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
